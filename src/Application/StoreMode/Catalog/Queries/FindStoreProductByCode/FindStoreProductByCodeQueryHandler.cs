using Application.StoreMode.Catalog.Dtos;
using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Catalog.Queries.FindStoreProductByCode;

public class FindStoreProductByCodeQueryHandler : IRequestHandler<FindStoreProductByCodeQuery, StoreProductResponse>
{
    private readonly IStoreRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Pricing.StorePricingService _pricing;

    public FindStoreProductByCodeQueryHandler(
        IStoreRepository repository, ICurrentUserService currentUser, Application.StoreMode.Pricing.StorePricingService pricing)
    {
        _repository = repository;
        _currentUser = currentUser;
        _pricing = pricing;
    }

    public async Task<StoreProductResponse> Handle(FindStoreProductByCodeQuery query, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var code = (query.Code ?? string.Empty).Trim();
        if (code.Length == 0)
            throw new BadRequestException("Barkod boşdur.");

        var product = await _repository.FindProductByCodeAsync(companyId, code, ct);
        decimal? scanned = null;

        // A weighed-goods label: 13 digits, "2" + 5-digit item code + 5-digit weight (grams / millilitres) + check digit.
        if (product is null && code.Length == 13 && code[0] == '2' && code.All(char.IsDigit))
        {
            var item = code.Substring(1, 5);
            var amount = decimal.Parse(code.Substring(6, 5));
            product = await _repository.FindProductByCodeAsync(companyId, item, ct)
                ?? await _repository.FindProductByCodeAsync(companyId, item.TrimStart('0'), ct);
            if (product is not null)
                scanned = product.Unit is Domain.Enums.UnitOfMeasure.Kg or Domain.Enums.UnitOfMeasure.Liter ? amount / 1000m : amount;
        }

        if (product is null)
            throw new NotFoundException("Bu barkodla aktiv məhsul tapılmadı.");

        decimal? stock = null;
        if (query.WarehouseId is { } warehouseId)
            stock = (await _repository.GetWarehouseQuantitiesAsync(companyId, warehouseId, new[] { product.Id }, ct))
                .GetValueOrDefault(product.Id);

        var response = StoreProductMapper.ToResponse(product, stock);
        response.ScannedQuantity = scanned;
        await _pricing.ApplyAsync(new[] { response }, query.WarehouseId, ct);
        return response;
    }
}
