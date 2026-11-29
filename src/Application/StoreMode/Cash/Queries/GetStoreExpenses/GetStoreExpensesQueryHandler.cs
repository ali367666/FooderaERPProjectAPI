using Application.StoreMode.Cash.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using Domain.Entities.StoreMode;
using MediatR;

namespace Application.StoreMode.Cash.Queries.GetStoreExpenses;

public class GetStoreExpensesQueryHandler : StoreExpensesHandlerBase, IRequestHandler<GetStoreExpensesQuery, StoreExpenseListResponse>
{
    private readonly IStoreExpenseRepository _expenses;
    private readonly IStoreRepository _store;
    private readonly ICurrentUserService _currentUser;

    public GetStoreExpensesQueryHandler(
        IStoreExpenseRepository expenses, IStoreRepository store, ICurrentUserService currentUser)
    {
        _expenses = expenses;
        _store = store;
        _currentUser = currentUser;
    }

    public async Task<StoreExpenseListResponse> Handle(GetStoreExpensesQuery query, CancellationToken ct)
    {
        DateTime? fromUtc = query.From is { } f ? ReportPeriodResolver.StoreFromUtc(f) : null;
        DateTime? toUtc = query.To is { } t ? ReportPeriodResolver.StoreToUtc(t) : null;

        var docs = await _expenses.SearchAsync(_currentUser.CompanyId, fromUtc, toUtc, ct);

        if (!string.IsNullOrWhiteSpace(query.Code))
            docs = docs.Where(d => d.DocumentNo.Contains(query.Code.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (!query.IncludeCancelled)
            docs = docs.Where(d => d.CancelledAtUtc == null).ToList();

        // Line filters keep a document when any of its lines matches.
        var payee = query.Payee?.Trim();
        bool LineMatches(StoreExpenseLine l)
            => (query.RegisterId is null || l.StoreCashRegisterId == query.RegisterId)
               && (query.ExpenseItemId is null || l.StoreExpenseItemId == query.ExpenseItemId)
               && (string.IsNullOrEmpty(payee) || (l.Payee ?? string.Empty).Contains(payee, StringComparison.OrdinalIgnoreCase));
        if (query.RegisterId is not null || query.ExpenseItemId is not null || !string.IsNullOrEmpty(payee))
            docs = docs.Where(d => d.Lines.Any(LineMatches)).ToList();

        var names = await _store.GetUserNamesAsync(docs.Select(d => d.CreatedByUserId).OfType<int>(), ct);
        var items = new List<StoreExpenseResponse>();
        foreach (var d in docs)
            items.Add(await MapExpenseAsync(d, names));

        var live = docs.Where(d => d.CancelledAtUtc == null).SelectMany(d => d.Lines).Where(LineMatches).ToList();
        return new StoreExpenseListResponse
        {
            Total = R2(live.Sum(l => l.Amount)),
            ByItem = live.GroupBy(l => l.StoreExpenseItem?.Name ?? string.Empty)
                .Select(g => new StoreExpenseItemTotal { Name = g.Key, Amount = R2(g.Sum(l => l.Amount)) })
                .OrderByDescending(x => x.Amount).ToList(),
            Items = items,
        };
    }
}
