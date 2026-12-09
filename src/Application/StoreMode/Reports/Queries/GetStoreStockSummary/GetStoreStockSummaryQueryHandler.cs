using Application.StoreMode.Reports.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreStockSummary;

public class GetStoreStockSummaryQueryHandler : StoreReportsHandlerBase, IRequestHandler<GetStoreStockSummaryQuery, StoreStockSummaryResponse>
{
    private readonly IStoreReportRepository _reports;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public GetStoreStockSummaryQueryHandler(
        IStoreReportRepository reports, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
    {
        _reports = reports;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<StoreStockSummaryResponse> Handle(GetStoreStockSummaryQuery q, CancellationToken ct)
    {
        var (fromUtc, toUtc) = Bounds(q.From, q.To);
        if (q.WarehouseId is { } wid) await _access.EnsureWarehouseAsync(wid, ct);
        var allowed = await _access.WarehouseScopeAsync(q.RestaurantId, ct);
        var rows = await _reports.GetStockSummaryAsync(_currentUser.CompanyId, fromUtc, toUtc, q.WarehouseId, allowed?.ToList(), q.CategoryId, ct);

        StoreStockSummaryRowResponse Sum(IEnumerable<StoreStockSummaryRowResponse> items)
        {
            var list = items.ToList();
            return new StoreStockSummaryRowResponse
            {
                OpeningQty = list.Sum(r => r.OpeningQty), OpeningValue = R2(list.Sum(r => r.OpeningValue)),
                InQty = list.Sum(r => r.InQty), InValue = R2(list.Sum(r => r.InValue)),
                OutQty = list.Sum(r => r.OutQty), OutValue = R2(list.Sum(r => r.OutValue)),
                ClosingQty = list.Sum(r => r.ClosingQty), ClosingValue = R2(list.Sum(r => r.ClosingValue)),
                SaleAmount = R2(list.Sum(r => r.SaleAmount)),
            };
        }

        var warehouses = rows.GroupBy(r => r.WarehouseId).Select(g =>
        {
            var items = g.Select(r =>
            {
                var closingQty = r.OpeningQty + r.InQty - r.OutQty;
                return new StoreStockSummaryRowResponse
                {
                    ProductId = r.ProductId, ProductName = r.ProductName, Barcode = r.Barcode,
                    PurchasePrice = r.PurchasePrice, SalePrice = r.SalePrice,
                    OpeningQty = r.OpeningQty, OpeningValue = R2(r.OpeningValue),
                    InQty = r.InQty, InValue = R2(r.InValue),
                    OutQty = r.OutQty, OutValue = R2(r.OutValue),
                    ClosingQty = closingQty, ClosingValue = R2(r.OpeningValue + r.InValue - r.OutValue),
                    SaleAmount = R2(closingQty * r.SalePrice),
                };
            }).OrderBy(r => r.ProductName, StringComparer.CurrentCultureIgnoreCase).ToList();
            return new StoreStockSummaryWarehouse { WarehouseId = g.Key, WarehouseName = g.First().WarehouseName, Rows = items, Total = Sum(items) };
        }).OrderBy(w => w.WarehouseName, StringComparer.CurrentCultureIgnoreCase).ToList();

        return new StoreStockSummaryResponse
        {
            From = q.From.Date, To = q.To.Date, Warehouses = warehouses,
            Total = Sum(warehouses.SelectMany(w => w.Rows)),
        };
    }
}
