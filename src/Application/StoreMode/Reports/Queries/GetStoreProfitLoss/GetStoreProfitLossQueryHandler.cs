using Application.StoreMode.Reports.Dtos.Response;
using Application.StoreMode.Reports.Queries.GetStoreSalesReport;
using Application.Common.Helpers;
using Application.StoreMode.Access;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreProfitLoss;

public class GetStoreProfitLossQueryHandler : IRequestHandler<GetStoreProfitLossQuery, StoreProfitLossResponse>
{
    private readonly IMediator _mediator;
    private readonly IStoreExpenseRepository _expenses;
    private readonly ICurrentUserService _currentUser;
    private readonly StoreAccessService _access;

    public GetStoreProfitLossQueryHandler(IMediator mediator, IStoreExpenseRepository expenses, ICurrentUserService currentUser, StoreAccessService access)
    {
        _mediator = mediator;
        _expenses = expenses;
        _currentUser = currentUser;
        _access = access;
    }

    private static decimal R2(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    public async Task<StoreProfitLossResponse> Handle(GetStoreProfitLossQuery q, CancellationToken ct)
    {
        var sales = await _mediator.Send(new GetStoreSalesReportQuery(q.From, q.To, q.RestaurantId, null, null, null, null, false), ct);

        var fromUtc = ReportPeriodResolver.StoreFromUtc(q.From);
        var toUtc = ReportPeriodResolver.StoreToUtc(q.To);
        var docs = (await _expenses.SearchAsync(_currentUser.CompanyId, fromUtc, toUtc, ct)).Where(d => d.CancelledAtUtc == null).ToList();
        var lines = docs.SelectMany(d => d.Lines.Select(l => (Day: DayOf(d.DocumentDate), Line: l))).ToList();
        // An expense belongs to the branch of the till it was paid from.
        if (await _access.BranchScopeAsync(q.RestaurantId, ct) is { } branches)
            lines = lines.Where(x => branches.Contains(x.Line.StoreCashRegister.RestaurantId)).ToList();

        var expenses = R2(lines.Sum(x => x.Line.Amount));
        var costOfGoods = R2(sales.CostOfGoods - sales.ReturnedCost);
        var gross = R2(sales.Profit);

        // One row per business day that had sales or expenses.
        var expenseByDay = lines.GroupBy(x => x.Day).ToDictionary(g => g.Key, g => R2(g.Sum(x => x.Line.Amount)));
        var salesByDay = sales.ByDay.ToDictionary(r => r.Key, r => r);
        var days = salesByDay.Keys.Union(expenseByDay.Keys).OrderBy(k => k, StringComparer.Ordinal).Select(day =>
        {
            salesByDay.TryGetValue(day, out var s);
            var exp = expenseByDay.GetValueOrDefault(day);
            var profit = R2(s?.Profit ?? 0m);
            return new StoreProfitLossDayResponse { Day = day, Sales = R2(s?.Amount ?? 0m), GrossProfit = profit, Expenses = exp, NetIncome = R2(profit - exp) };
        }).ToList();

        return new StoreProfitLossResponse
        {
            From = q.From.Date,
            To = q.To.Date,
            SalesCount = sales.SalesCount,
            Sales = R2(sales.NetAfterReturns),
            CostOfGoods = costOfGoods,
            GrossProfit = gross,
            Expenses = expenses,
            NetIncome = R2(gross - expenses),
            ExpensesByItem = lines.GroupBy(x => x.Line.StoreExpenseItem?.Name ?? string.Empty)
                .Select(g => new StoreProfitLossExpenseResponse { Name = g.Key, Amount = R2(g.Sum(x => x.Line.Amount)) })
                .OrderByDescending(x => x.Amount).ToList(),
            Days = days,
        };
    }

    private static string DayOf(DateTime utc) => (BusinessTime.FromUtc(utc) - ReportPeriodResolver.DayStart).Date.ToString("yyyy-MM-dd");
}
