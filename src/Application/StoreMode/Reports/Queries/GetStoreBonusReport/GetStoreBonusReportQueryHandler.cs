using Application.StoreMode.Reports.Dtos.Response;
using Application.StoreMode.Reports.Models;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreBonusReport;

public class GetStoreBonusReportQueryHandler : StoreReportsHandlerBase, IRequestHandler<GetStoreBonusReportQuery, StoreBonusReportResponse>
{
    private readonly IStoreReportRepository _reports;
    private readonly ICurrentUserService _currentUser;

    public GetStoreBonusReportQueryHandler(IStoreReportRepository reports, ICurrentUserService currentUser)
    {
        _reports = reports;
        _currentUser = currentUser;
    }

    /// <summary>The bonus customers: everyone who had a bonus balance, a bonus movement in the period, or has a balance now.</summary>
    public async Task<StoreBonusReportResponse> Handle(GetStoreBonusReportQuery q, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var (fromUtc, toUtc) = Bounds(q.From, q.To);
        var entries = await _reports.GetBonusEntriesAsync(companyId, fromUtc, toUtc, ct);
        var opening = (await _reports.GetBonusBalancesAsync(companyId, fromUtc, ct)).ToDictionary(b => b.CustomerId);
        var current = (await _reports.GetBonusBalancesAsync(companyId, null, ct)).ToDictionary(b => b.CustomerId);

        var byCustomer = entries.GroupBy(e => e.CustomerId).ToDictionary(g => g.Key, g => g.ToList());
        var ids = byCustomer.Keys
            .Concat(opening.Where(o => o.Value.Amount != 0).Select(o => o.Key))
            .Concat(current.Where(o => o.Value.Amount != 0).Select(o => o.Key))
            .Distinct();

        var rows = ids.Select(id =>
        {
            var g = byCustomer.GetValueOrDefault(id) ?? new List<BonusRow>();
            var open = opening.TryGetValue(id, out var o) ? o.Amount : 0m;
            var net = g.Sum(e => e.Amount);
            var name = g.FirstOrDefault()?.CustomerName ?? o?.CustomerName ?? current[id].CustomerName;
            return new StoreBonusReportRow
            {
                CustomerId = id,
                CustomerName = name,
                Earned = g.Where(e => e.Type == StoreBonusEntryType.Earned).Sum(e => e.Amount),
                Spent = -g.Where(e => e.Type == StoreBonusEntryType.Spent).Sum(e => e.Amount),
                Reversed = -g.Where(e => e.Type == StoreBonusEntryType.Reversal).Sum(e => e.Amount),
                Refunded = g.Where(e => e.Type == StoreBonusEntryType.Refund).Sum(e => e.Amount),
                Adjusted = g.Where(e => e.Type == StoreBonusEntryType.Adjustment).Sum(e => e.Amount),
                Expired = -g.Where(e => e.Type == StoreBonusEntryType.Expired).Sum(e => e.Amount),
                Net = net,
                Opening = open,
                Increase = g.Where(e => e.Amount > 0).Sum(e => e.Amount),
                Decrease = -g.Where(e => e.Amount < 0).Sum(e => e.Amount),
                Closing = open + net,
                Current = current.TryGetValue(id, out var c) ? c.Amount : 0m,
            };
        }).OrderBy(r => r.CustomerName, StringComparer.CurrentCultureIgnoreCase).ToList();

        return new StoreBonusReportResponse
        {
            TotalEarned = rows.Sum(r => r.Earned),
            TotalSpent = rows.Sum(r => r.Spent),
            TotalReversed = rows.Sum(r => r.Reversed),
            Customers = rows,
        };
    }
}
