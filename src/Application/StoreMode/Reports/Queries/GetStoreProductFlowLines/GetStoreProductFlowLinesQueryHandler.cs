using Application.StoreMode.Reports.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreProductFlowLines;

public class GetStoreProductFlowLinesQueryHandler : StoreProductFlowHandlerBase, IRequestHandler<GetStoreProductFlowLinesQuery, List<StoreProductFlowLineResponse>>
{
    private readonly IStoreReportRepository _reports;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public GetStoreProductFlowLinesQueryHandler(
        IStoreReportRepository reports, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
    {
        _reports = reports;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<List<StoreProductFlowLineResponse>> Handle(GetStoreProductFlowLinesQuery q, CancellationToken ct)
    {
        var fromUtc = ReportPeriodResolver.StoreFromUtc(q.From);
        var toUtc = ReportPeriodResolver.StoreToUtc(q.To);
        if (q.WarehouseId is { } wid) await _access.EnsureWarehouseAsync(wid, ct);
        var allowed = await _access.WarehouseScopeAsync(q.RestaurantId, ct);

        var lines = await _reports.GetProductMovementLinesAsync(_currentUser.CompanyId, q.ProductId, fromUtc, toUtc, q.WarehouseId, allowed?.ToList(), ct);
        return lines.Select(l => new StoreProductFlowLineResponse
        {
            CreatedAtUtc = l.CreatedAtUtc,
            WarehouseId = l.WarehouseId,
            WarehouseName = l.WarehouseName,
            Bucket = BucketOf(l.Type),
            Quantity = l.Quantity,
            UnitCost = l.UnitCost,
            Value = R2(l.Quantity * l.UnitCost),
            BalanceAfter = l.BalanceAfter,
            DocumentType = l.DocumentType,
            DocumentNo = l.DocumentNo,
            Reason = l.Reason,
        }).ToList();
    }
}
