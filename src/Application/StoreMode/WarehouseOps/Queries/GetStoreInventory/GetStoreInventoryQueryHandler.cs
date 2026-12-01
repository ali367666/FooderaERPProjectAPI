using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Queries.GetStoreInventory;

public class GetStoreInventoryQueryHandler : StoreInventoryHandlerBase, IRequestHandler<GetStoreInventoryQuery, StoreInventoryResponse>
{
    private readonly IStoreWarehouseOpsRepository _ops;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public GetStoreInventoryQueryHandler(
        IStoreWarehouseOpsRepository ops, IStoreRepository store, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
        : base(store)
    {
        _ops = ops;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<StoreInventoryResponse> Handle(GetStoreInventoryQuery query, CancellationToken ct)
    {
        var inv = await _ops.GetInventoryAsync(query.Id, _currentUser.CompanyId, ct) ?? throw new NotFoundException("İnventarizasiya tapılmadı.");
        await _access.EnsureWarehouseAsync(inv.WarehouseId, ct);
        return await MapAsync(inv, includeLines: true, ct);
    }
}
