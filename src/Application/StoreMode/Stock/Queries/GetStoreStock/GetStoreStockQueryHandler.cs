using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Stock.Queries.GetStoreStock;

public class GetStoreStockQueryHandler : StoreStockHandlerBase, IRequestHandler<GetStoreStockQuery, List<StoreStockBalanceResponse>>
{
    private readonly IStoreRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public GetStoreStockQueryHandler(
        IStoreRepository repository, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
    {
        _repository = repository;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<List<StoreStockBalanceResponse>> Handle(GetStoreStockQuery query, CancellationToken ct)
    {
        if (query.WarehouseId is { } wid) await _access.EnsureWarehouseAsync(wid, ct);
        var rows = await _repository.SearchBalancesAsync(
            _currentUser.CompanyId, query.WarehouseId, query.Term, query.LowOnly, ct);
        if (await _access.AllowedWarehousesAsync(ct) is { } allowedWarehouses)
            rows = rows.Where(r => allowedWarehouses.Contains(r.WarehouseId)).ToList();
        // With FIFO / LIFO the stock is worth what its cost layers say, not the average cost.
        var layerValues = await _repository.GetLayerStockValuesAsync(_currentUser.CompanyId, ct);
        return rows.Select(b => Map(b, layerValues)).ToList();
    }
}
