using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Queries.GetStoreTransfer;

public class GetStoreTransferQueryHandler : StoreTransfersHandlerBase, IRequestHandler<GetStoreTransferQuery, StoreTransferResponse>
{
    private readonly IStoreWarehouseOpsRepository _ops;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public GetStoreTransferQueryHandler(
        IStoreWarehouseOpsRepository ops, IStoreRepository store, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
        : base(store)
    {
        _ops = ops;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<StoreTransferResponse> Handle(GetStoreTransferQuery query, CancellationToken ct)
    {
        var transfer = await _ops.GetTransferAsync(query.Id, _currentUser.CompanyId, ct) ?? throw new NotFoundException("Transfer tapılmadı.");
        await _access.EnsureAnyWarehouseAsync(ct, transfer.FromWarehouseId, transfer.ToWarehouseId);
        return await MapAsync(transfer, true, ct);
    }
}
