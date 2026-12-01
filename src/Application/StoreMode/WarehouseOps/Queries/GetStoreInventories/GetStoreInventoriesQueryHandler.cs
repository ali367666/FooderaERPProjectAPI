using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Queries.GetStoreInventories;

public class GetStoreInventoriesQueryHandler : StoreInventoryHandlerBase, IRequestHandler<GetStoreInventoriesQuery, List<StoreInventoryResponse>>
{
    private readonly IStoreWarehouseOpsRepository _ops;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public GetStoreInventoriesQueryHandler(
        IStoreWarehouseOpsRepository ops, IStoreRepository store, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
        : base(store)
    {
        _ops = ops;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<List<StoreInventoryResponse>> Handle(GetStoreInventoriesQuery query, CancellationToken ct)
    {
        var rows = await _ops.SearchInventoriesAsync(_currentUser.CompanyId, query.WarehouseId, query.Status, ct);
        if (await _access.AllowedWarehousesAsync(ct) is { } allowedWarehouses)
            rows = rows.Where(r => allowedWarehouses.Contains(r.WarehouseId)).ToList();
        var result = new List<StoreInventoryResponse>();
        foreach (var r in rows)
            result.Add(await MapAsync(r, includeLines: false, ct));
        return result;
    }
}
