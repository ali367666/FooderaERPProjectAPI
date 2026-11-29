using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Queries.GetStoreTransfers;

public class GetStoreTransfersQueryHandler : StoreTransfersHandlerBase, IRequestHandler<GetStoreTransfersQuery, List<StoreTransferResponse>>
{
    private readonly IStoreWarehouseOpsRepository _ops;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public GetStoreTransfersQueryHandler(
        IStoreWarehouseOpsRepository ops, IStoreRepository store, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
        : base(store)
    {
        _ops = ops;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<List<StoreTransferResponse>> Handle(GetStoreTransfersQuery query, CancellationToken ct)
    {
        DateTime? fromUtc = query.From is { } f ? ReportPeriodResolver.StoreFromUtc(f) : null;
        DateTime? toUtc = query.To is { } t ? ReportPeriodResolver.StoreToUtc(t) : null;

        var rows = await _ops.SearchTransfersAsync(_currentUser.CompanyId, query.Status, query.WarehouseId, fromUtc, toUtc, ct);
        if (await _access.AllowedWarehousesAsync(ct) is { } allowedWarehouses)
            rows = rows.Where(r => allowedWarehouses.Contains(r.FromWarehouseId) || allowedWarehouses.Contains(r.ToWarehouseId)).ToList();
        var result = new List<StoreTransferResponse>();
        foreach (var r in rows)
            result.Add(await MapAsync(r, false, ct));
        return result;
    }
}
