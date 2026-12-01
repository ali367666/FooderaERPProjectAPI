using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Sales;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Returns.Queries.FindStoreSaleForReturn;

public class FindStoreSaleForReturnQueryHandler : IRequestHandler<FindStoreSaleForReturnQuery, StoreSaleForReturnResponse>
{
    private readonly IStoreRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly StoreSaleProcessor _sales;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public FindStoreSaleForReturnQueryHandler(
        IStoreRepository repository, ICurrentUserService currentUser, StoreSaleProcessor sales, Application.StoreMode.Access.StoreAccessService access)
    {
        _repository = repository;
        _currentUser = currentUser;
        _sales = sales;
        _access = access;
    }

    public async Task<StoreSaleForReturnResponse> Handle(FindStoreSaleForReturnQuery query, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var sale = await _repository.GetSaleByDocumentNoAsync(companyId, (query.DocumentNo ?? string.Empty).Trim(), ct)
            ?? throw new NotFoundException("Bu nömrəli çek tapılmadı.");
        await _access.EnsureBranchAsync(sale.RestaurantId, ct);
        if (sale.Status != StoreSaleStatus.Completed)
            throw new BadRequestException("Bu çek ləğv edilib; ondan qaytarma olmaz.");

        var previous = await _repository.GetReturnsForSaleAsync(sale.Id, ct);
        var returnedQty = previous.SelectMany(r => r.Lines).GroupBy(l => l.StoreSaleLineId).ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));
        var products = (await _repository.GetProductsByIdsAsync(companyId, sale.Lines.Select(l => l.StoreProductId).Distinct().ToList(), ct))
            .ToDictionary(p => p.Id);
        var serials = (await _repository.GetSerialUnitsForSaleLinesAsync(sale.Lines.Select(l => l.Id).ToList(), ct))
            .Where(u => u.Status == StoreSerialStatus.Sold)
            .GroupBy(u => u.StoreSaleLineId!.Value)
            .ToDictionary(g => g.Key, g => g.Select(u => u.SerialNumber).OrderBy(x => x).ToList());

        return new StoreSaleForReturnResponse
        {
            Sale = await _sales.MapAsync(sale, ct),
            Lines = sale.Lines.OrderBy(l => l.Id).Select(l =>
            {
                var returned = returnedQty.GetValueOrDefault(l.Id);
                return new StoreReturnableLineResponse
                {
                    SaleLineId = l.Id,
                    ProductId = l.StoreProductId,
                    ProductName = l.ProductName,
                    TracksSerial = products.TryGetValue(l.StoreProductId, out var p) && p.TracksSerial,
                    SoldQuantity = l.Quantity,
                    ReturnedQuantity = returned,
                    ReturnableQuantity = l.Quantity - returned,
                    UnitAmount = Math.Round(l.LineTotal / l.Quantity, 4, MidpointRounding.AwayFromZero),
                    SoldSerials = serials.GetValueOrDefault(l.Id) ?? new(),
                };
            }).ToList(),
        };
    }
}
