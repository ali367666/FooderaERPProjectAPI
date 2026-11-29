using Application.StoreMode.Catalog.Dtos;
using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Catalog.Queries.GetStoreProduct;

public class GetStoreProductQueryHandler : IRequestHandler<GetStoreProductQuery, StoreProductResponse>
{
    private readonly IStoreRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Pricing.StorePricingService _pricing;

    public GetStoreProductQueryHandler(
        IStoreRepository repository, ICurrentUserService currentUser, Application.StoreMode.Pricing.StorePricingService pricing)
    {
        _repository = repository;
        _currentUser = currentUser;
        _pricing = pricing;
    }

    public async Task<StoreProductResponse> Handle(GetStoreProductQuery query, CancellationToken ct)
    {
        var product = await _repository.GetProductAsync(query.Id, _currentUser.CompanyId, ct)
            ?? throw new NotFoundException("Məhsul tapılmadı.");
        var response = StoreProductMapper.ToResponse(product);
        await _pricing.ApplyAsync(new[] { response }, query.WarehouseId, ct);
        return response;
    }
}
