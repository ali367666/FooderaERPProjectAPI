using Application.StoreMode.Catalog.Dtos;
using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Catalog.Queries.SearchStoreProducts;

public class SearchStoreProductsQueryHandler : IRequestHandler<SearchStoreProductsQuery, StoreProductPageResponse>
{
    private readonly IStoreRepository _repository;
    private readonly IStoreTradeRepository _trade;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Pricing.StorePricingService _pricing;

    public SearchStoreProductsQueryHandler(
        IStoreRepository repository, IStoreTradeRepository trade, ICurrentUserService currentUser, Application.StoreMode.Pricing.StorePricingService pricing)
    {
        _repository = repository;
        _trade = trade;
        _currentUser = currentUser;
        _pricing = pricing;
    }

    public async Task<StoreProductPageResponse> Handle(SearchStoreProductsQuery query, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var pageSize = Math.Clamp(query.PageSize, 1, 2000);
        var page = Math.Max(1, query.Page);

        var (items, total) = await _repository.SearchProductsAsync(
            companyId, query.Term, query.CategoryId, query.IsActive, (page - 1) * pageSize, pageSize, ct, query.NewestFirst);

        Dictionary<int, decimal>? stock = null;
        if (query.WarehouseId is { } warehouseId)
            stock = await _repository.GetWarehouseQuantitiesAsync(companyId, warehouseId, items.Select(i => i.Id).ToList(), ct);

        var result = new StoreProductPageResponse
        {
            Total = total,
            Items = items.Select(p => StoreProductMapper.ToResponse(
                p, stock is null ? null : stock.GetValueOrDefault(p.Id))).ToList(),
        };
        var suppliers = await _trade.GetLastSupplierNamesAsync(companyId, items.Select(i => i.Id).ToList(), ct);
        foreach (var item in result.Items)
            item.SupplierName = suppliers.GetValueOrDefault(item.Id);
        await _pricing.ApplyAsync(result.Items, query.WarehouseId, ct);
        return result;
    }
}
