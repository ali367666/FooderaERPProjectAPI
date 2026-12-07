using Application.StoreMode.Reports.Dtos.Response;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreSalesReport;

public class GetStoreSalesReportQueryHandler : StoreReportsHandlerBase, IRequestHandler<GetStoreSalesReportQuery, StoreSalesReportResponse>
{
    private readonly IStoreReportRepository _reports;
    private readonly IStoreRepository _store;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public GetStoreSalesReportQueryHandler(
        IStoreReportRepository reports, IStoreRepository store, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
    {
        _reports = reports;
        _store = store;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<StoreSalesReportResponse> Handle(GetStoreSalesReportQuery q, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var (fromUtc, toUtc) = Bounds(q.From, q.To);

        var branches = await _access.AllowedBranchesAsync(ct);
        var lines = await _reports.GetSaleLinesAsync(companyId, fromUtc, toUtc, q.RestaurantId, q.WarehouseId, q.CashierUserId, q.CategoryId, q.ProductId, ct, branches);
        var headers = await _reports.GetSaleHeadersAsync(companyId, fromUtc, toUtc, q.RestaurantId, q.WarehouseId, q.CashierUserId, ct, branches);
        var returns = await _reports.GetReturnsAsync(companyId, fromUtc, toUtc, q.RestaurantId, q.WarehouseId, ct, branches);
        var names = await _store.GetUserNamesAsync(
            lines.Select(l => l.CashierUserId).Concat(headers.Select(h => h.CashierUserId)).OfType<int>(), ct);

        var completed = headers.Where(h => h.Status == StoreSaleStatus.Completed).ToList();
        var cancelled = headers.Where(h => h.Status == StoreSaleStatus.Cancelled).ToList();

        // With a product or category filter only the matching lines count, otherwise the whole receipts.
        var filtered = q.CategoryId != null || q.ProductId != null;
        var net = filtered ? lines.Sum(l => l.LineTotal) : completed.Sum(h => h.Total);
        var cost = lines.Sum(l => l.Cost);
        var returnsTotal = filtered ? 0m : returns.Sum(r => r.Total);
        var returnedCost = filtered ? 0m : returns.Sum(r => r.SellableCost);

        string Day(DateTime utc) => (BusinessTime.FromUtc(utc) - ReportPeriodResolver.DayStart).Date.ToString("yyyy-MM-dd");

        List<StoreReportRow> Group<T>(IEnumerable<T> source, Func<T, string> key, Func<T, string> name, Func<T, decimal> qty, Func<T, decimal> amount, Func<T, decimal> cst)
            => source.GroupBy(key).Select(g => new StoreReportRow
            {
                Key = g.Key,
                Name = name(g.First()),
                Count = g.Count(),
                Quantity = g.Sum(qty),
                Amount = R2(g.Sum(amount)),
                Cost = R2(g.Sum(cst)),
                Profit = R2(g.Sum(amount) - g.Sum(cst)),
            }).ToList();

        var byPayment = completed.SelectMany(h => h.Payments.Select(p => (p.Method, p.Amount))).GroupBy(p => p.Method)
            .Select(g => new StoreReportRow
            {
                Key = ((int)g.Key).ToString(),
                Name = g.Key.ToString(),
                Count = g.Count(),
                Amount = R2(g.Sum(p => p.Amount)),
            }).OrderByDescending(r => r.Amount).ToList();
        // Cash is what stayed in the till: handed over minus the change given back.
        var cashRow = byPayment.FirstOrDefault(r => r.Key == ((int)StorePaymentMethod.Cash).ToString());
        if (cashRow is not null)
            cashRow.Amount = R2(cashRow.Amount - completed.Sum(h => h.ChangeAmount));

        var response = new StoreSalesReportResponse
        {
            From = q.From.Date,
            To = q.To.Date,
            SalesCount = completed.Count,
            GrossSales = R2(lines.Sum(l => l.Gross)),
            Discounts = R2(lines.Sum(l => l.Discount)),
            NetSales = R2(net),
            Vat = R2(lines.Sum(l => l.Vat)),
            CostOfGoods = R2(cost),
            AverageReceipt = completed.Count == 0 ? 0 : R2(completed.Sum(h => h.Total) / completed.Count),
            CancelledCount = cancelled.Count,
            CancelledTotal = R2(cancelled.Sum(h => h.Total)),
            ReturnsCount = filtered ? 0 : returns.Count,
            ReturnsTotal = R2(returnsTotal),
            ReturnedCost = R2(returnedCost),
            NetAfterReturns = R2(net - returnsTotal),
            Profit = R2(net - returnsTotal - (cost - returnedCost)),
            ByDay = Group(lines, l => Day(l.CreatedAtUtc), l => Day(l.CreatedAtUtc), l => l.Quantity, l => l.LineTotal, l => l.Cost)
                .OrderBy(r => r.Key).ToList(),
            ByProduct = Group(lines, l => l.ProductId.ToString(), l => l.ProductName, l => l.Quantity, l => l.LineTotal, l => l.Cost)
                .OrderByDescending(r => r.Amount).ToList(),
            ByCategory = Group(lines, l => (l.CategoryId ?? 0).ToString(), l => l.CategoryName ?? "Kateqoriyasız", l => l.Quantity, l => l.LineTotal, l => l.Cost)
                .OrderByDescending(r => r.Amount).ToList(),
            ByCashier = Group(lines, l => (l.CashierUserId ?? 0).ToString(),
                l => l.CashierUserId is { } id && names.TryGetValue(id, out var n) ? n : "—", l => l.Quantity, l => l.LineTotal, l => l.Cost)
                .OrderByDescending(r => r.Amount).ToList(),
            ByRegister = Group(lines, l => l.RegisterId.ToString(), l => l.RegisterName, l => l.Quantity, l => l.LineTotal, l => l.Cost)
                .OrderByDescending(r => r.Amount).ToList(),
            ByPayment = byPayment,
        };

        if (q.IncludeUnsold)
        {
            // With a branch picked, "unsold" means unsold there, and the stock shown is what that branch's warehouses hold.
            var warehouseIds = q.RestaurantId is null ? null : await _access.WarehouseScopeAsync(q.RestaurantId, ct);
            response.Unsold = (await _reports.GetUnsoldProductsAsync(companyId, fromUtc, toUtc, q.WarehouseId, 100, ct, q.RestaurantId, warehouseIds))
                .Select(u => new StoreUnsoldProduct { ProductId = u.ProductId, ProductName = u.ProductName, CategoryName = u.CategoryName, Stock = u.Stock }).ToList();
        }

        return response;
    }
}
