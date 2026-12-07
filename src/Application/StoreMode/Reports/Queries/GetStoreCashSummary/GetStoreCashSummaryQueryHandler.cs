using Application.StoreMode.Reports.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreCashSummary;

public class GetStoreCashSummaryQueryHandler : StoreReportsHandlerBase, IRequestHandler<GetStoreCashSummaryQuery, StoreCashSummaryResponse>
{
    private readonly IStoreReportRepository _reports;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public GetStoreCashSummaryQueryHandler(
        IStoreReportRepository reports, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
    {
        _reports = reports;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<StoreCashSummaryResponse> Handle(GetStoreCashSummaryQuery q, CancellationToken ct)
    {
        var (fromUtc, toUtc) = Bounds(q.From, q.To);
        var branches = await _access.BranchScopeAsync(q.RestaurantId, ct);
        var ledger = await _reports.GetCashLedgerAsync(_currentUser.CompanyId, toUtc, branches, ct);

        var rows = ledger.Registers.Select(r =>
        {
            var events = ledger.Events.Where(e => e.RegisterId == r.Id).ToList();
            var opening = events.Where(e => e.AtUtc < fromUtc).Sum(e => e.Amount);
            var income = events.Where(e => e.AtUtc >= fromUtc && e.Amount > 0).Sum(e => e.Amount);
            var outcome = -events.Where(e => e.AtUtc >= fromUtc && e.Amount < 0).Sum(e => e.Amount);
            return new StoreCashSummaryRow
            {
                RegisterId = r.Id,
                RegisterName = r.Name,
                Opening = R2(opening),
                Income = R2(income),
                Outcome = R2(outcome),
                Closing = R2(opening + income - outcome),
            };
        }).ToList();

        return new StoreCashSummaryResponse
        {
            From = q.From.Date,
            To = q.To.Date,
            Registers = rows,
            Total = new StoreCashSummaryRow
            {
                RegisterName = "Cəmi",
                Opening = rows.Sum(r => r.Opening),
                Income = rows.Sum(r => r.Income),
                Outcome = rows.Sum(r => r.Outcome),
                Closing = rows.Sum(r => r.Closing),
            },
        };
    }
}
