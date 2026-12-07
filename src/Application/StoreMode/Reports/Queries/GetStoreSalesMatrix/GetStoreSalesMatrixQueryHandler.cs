using Application.StoreMode.Reports.Dtos.Response;
using Application.StoreMode.Reports.Models;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreSalesMatrix;

public class GetStoreSalesMatrixQueryHandler : StoreReportsHandlerBase, IRequestHandler<GetStoreSalesMatrixQuery, StoreSalesMatrixResponse>
{
    private readonly IStoreReportRepository _reports;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;
    private static readonly string[] MatrixGroups = { "day", "customer", "register", "supplier", "product", "document" };
    private static readonly string[] MatrixSorts = { "quantity", "turnover", "grossTurnover", "cost", "profit", "profitPercent" };

    public GetStoreSalesMatrixQueryHandler(
        IStoreReportRepository reports, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
    {
        _reports = reports;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<StoreSalesMatrixResponse> Handle(GetStoreSalesMatrixQuery query, CancellationToken ct)
    {
        var q = query.Request;
        var groups = q.GroupBy.Select(g => g?.Trim() ?? "").Where(g => g.Length > 0).Distinct().ToList();
        if (groups.Any(g => !MatrixGroups.Contains(g)))
            throw new Application.Common.Exceptions.BadRequestException("Qruplaşdırma növü yanlışdır.");
        if (!string.IsNullOrWhiteSpace(q.SortBy) && !MatrixSorts.Contains(q.SortBy))
            throw new Application.Common.Exceptions.BadRequestException("Sıralama sahəsi yanlışdır.");

        var (fromUtc, toUtc) = Bounds(q.From, q.To);
        var branches = await _access.BranchScopeAsync(q.RestaurantId, ct);
        var rows = await _reports.GetSaleDetailLinesAsync(_currentUser.CompanyId, fromUtc, toUtc, branches, NullIfEmpty(q.CustomerIds), NullIfEmpty(q.RegisterIds), NullIfEmpty(q.ProductIds), ct);
        if (NullIfEmpty(q.SupplierIds) is { } suppliers)
            rows = rows.Where(r => r.SupplierId != null && suppliers.Contains(r.SupplierId.Value)).ToList();

        string Day(DateTime utc) => (BusinessTime.FromUtc(utc) - ReportPeriodResolver.DayStart).Date.ToString("yyyy-MM-dd");

        (string Key, string Name) KeyOf(string group, SaleDetailRow r) => group switch
        {
            "day" => (Day(r.CreatedAtUtc), Day(r.CreatedAtUtc)),
            "customer" => ((r.CustomerId ?? 0).ToString(), r.CustomerName ?? "Müştərisiz"),
            "register" => (r.RegisterId.ToString(), r.RegisterName),
            "supplier" => ((r.SupplierId ?? 0).ToString(), r.SupplierName ?? "Tədarükçüsüz"),
            "product" => (r.ProductId.ToString(), r.ProductName),
            _ => (r.SaleId.ToString(), r.DocumentNo),
        };

        StoreSalesMatrixNode Node(string key, string name, string? group, List<SaleDetailRow> items)
        {
            var turnover = items.Sum(i => i.LineTotal);
            var cost = items.Sum(i => i.Cost);
            return new StoreSalesMatrixNode
            {
                Key = key,
                Name = name,
                Group = group,
                Quantity = items.Sum(i => i.Quantity),
                Turnover = R2(turnover),
                GrossTurnover = R2(items.Sum(i => i.Gross)),
                Cost = R2(cost),
                Profit = R2(turnover - cost),
                ProfitPercent = turnover == 0 ? 0 : R2((turnover - cost) / turnover * 100m),
            };
        }

        decimal Sort(StoreSalesMatrixNode n) => q.SortBy switch
        {
            "quantity" => n.Quantity,
            "turnover" => n.Turnover,
            "grossTurnover" => n.GrossTurnover,
            "cost" => n.Cost,
            "profit" => n.Profit,
            _ => n.ProfitPercent,
        };

        List<StoreSalesMatrixNode> Build(List<SaleDetailRow> items, int level)
        {
            if (level >= groups.Count) return new();
            var group = groups[level];
            var nodes = items.GroupBy(i => KeyOf(group, i)).Select(g =>
            {
                var node = Node(g.Key.Key, g.Key.Name, group, g.ToList());
                node.Children = Build(g.ToList(), level + 1);
                return node;
            });
            if (string.IsNullOrWhiteSpace(q.SortBy))
                return nodes.OrderBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            return (q.SortDesc ? nodes.OrderByDescending(Sort) : nodes.OrderBy(Sort)).ToList();
        }

        var total = Node("total", "Cəmi", null, rows);
        total.Children = Build(rows, 0);
        return new StoreSalesMatrixResponse { From = q.From.Date, To = q.To.Date, GroupBy = groups, Total = total };
    }

    private static List<int>? NullIfEmpty(List<int>? ids) => ids is { Count: > 0 } ? ids : null;
}
