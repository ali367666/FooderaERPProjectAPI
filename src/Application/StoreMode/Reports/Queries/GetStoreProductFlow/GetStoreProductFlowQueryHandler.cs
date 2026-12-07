using Application.StoreMode.Reports.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreProductFlow;

public class GetStoreProductFlowQueryHandler : StoreProductFlowHandlerBase, IRequestHandler<GetStoreProductFlowQuery, StoreProductFlowResponse>
{
    private readonly IStoreReportRepository _reports;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;
    /// <summary>The kinds of movement shown as columns, in order.</summary>
    public GetStoreProductFlowQueryHandler(
        IStoreReportRepository reports, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
    {
        _reports = reports;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<StoreProductFlowResponse> Handle(GetStoreProductFlowQuery q, CancellationToken ct)
    {
        var fromUtc = ReportPeriodResolver.StoreFromUtc(q.From);
        var toUtc = ReportPeriodResolver.StoreToUtc(q.To);
        if (q.WarehouseId is { } wid) await _access.EnsureWarehouseAsync(wid, ct);
        var allowed = await _access.WarehouseScopeAsync(q.RestaurantId, ct);

        var flat = await _reports.GetProductFlowAsync(_currentUser.CompanyId, fromUtc, toUtc, q.WarehouseId, allowed?.ToList(), q.CategoryId, q.ProductId, ct);

        var rows = flat.GroupBy(r => (r.WarehouseId, r.ProductId)).Select(g =>
        {
            var first = g.First();
            var row = Empty();
            row.WarehouseId = first.WarehouseId;
            row.WarehouseName = first.WarehouseName;
            row.ProductId = first.ProductId;
            row.ProductName = first.ProductName;
            row.Barcode = first.Barcode;
            row.CategoryId = first.CategoryId;
            row.CategoryName = first.CategoryName;
            foreach (var r in g)
            {
                row.Opening.Qty += r.OpeningQty;
                row.Opening.Value += r.OpeningValue;
                var move = row.Moves[BucketOf(r.Type)];
                move.Qty += r.PeriodQty;
                move.Value += r.PeriodValue;
            }
            row.Opening.Qty = R3(row.Opening.Qty);
            row.Opening.Value = R2(row.Opening.Value);
            foreach (var m in row.Moves.Values) { m.Qty = R3(m.Qty); m.Value = R2(m.Value); }
            Close(row);
            return row;
        })
        .OrderBy(r => r.WarehouseName, StringComparer.CurrentCultureIgnoreCase).ThenBy(r => r.ProductName, StringComparer.CurrentCultureIgnoreCase)
        .ToList();

        var total = Empty();
        foreach (var r in rows)
        {
            total.Opening.Qty += r.Opening.Qty;
            total.Opening.Value += r.Opening.Value;
            foreach (var b in Buckets)
            {
                total.Moves[b].Qty += r.Moves[b].Qty;
                total.Moves[b].Value += r.Moves[b].Value;
            }
        }
        total.Opening.Qty = R3(total.Opening.Qty);
        total.Opening.Value = R2(total.Opening.Value);
        foreach (var m in total.Moves.Values) { m.Qty = R3(m.Qty); m.Value = R2(m.Value); }
        Close(total);

        return new StoreProductFlowResponse { From = q.From.Date, To = q.To.Date, Total = total, Rows = rows };
    }

    private static decimal R3(decimal v) => Math.Round(v, 3, MidpointRounding.AwayFromZero);

    private static StoreProductFlowRowResponse Empty() => new()
    {
        Moves = Buckets.ToDictionary(b => b, _ => new StoreProductFlowFigure()),
    };

    private static void Close(StoreProductFlowRowResponse row)
    {
        row.Closing.Qty = R3(row.Opening.Qty + row.Moves.Values.Sum(m => m.Qty));
        row.Closing.Value = R2(row.Opening.Value + row.Moves.Values.Sum(m => m.Value));
    }
}
