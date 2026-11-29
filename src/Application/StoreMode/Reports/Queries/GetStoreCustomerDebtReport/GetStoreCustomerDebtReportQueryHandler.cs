using Application.StoreMode.Reports.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreCustomerDebtReport;

public class GetStoreCustomerDebtReportQueryHandler : StoreReportsHandlerBase, IRequestHandler<GetStoreCustomerDebtReportQuery, StoreCustomerDebtReportResponse>
{
    private readonly IStoreReportRepository _reports;
    private readonly ICurrentUserService _currentUser;

    public GetStoreCustomerDebtReportQueryHandler(IStoreReportRepository reports, ICurrentUserService currentUser)
    {
        _reports = reports;
        _currentUser = currentUser;
    }

    public async Task<StoreCustomerDebtReportResponse> Handle(GetStoreCustomerDebtReportQuery q, CancellationToken ct)
    {
        var entries = await _reports.GetCustomerLedgerAsync(_currentUser.CompanyId, ct);
        var today = DateTime.UtcNow.Date;
        var rows = new List<StoreCustomerDebtRow>();

        foreach (var customer in entries.GroupBy(e => e.CustomerId))
        {
            // Payments and credits settle the oldest debts first; what is left is aged by when it arose.
            var open = new List<(DateTime Date, decimal Amount)>();
            foreach (var e in customer)
            {
                if (e.Amount > 0)
                {
                    open.Add((e.EntryDate, e.Amount));
                    continue;
                }

                var pay = -e.Amount;
                for (var i = 0; i < open.Count && pay > 0; i++)
                {
                    var used = Math.Min(open[i].Amount, pay);
                    open[i] = (open[i].Date, open[i].Amount - used);
                    pay -= used;
                }
            }

            open = open.Where(o => o.Amount > 0).ToList();
            var debt = open.Sum(o => o.Amount);
            if (debt <= 0)
                continue;

            var row = new StoreCustomerDebtRow
            {
                CustomerId = customer.Key,
                CustomerName = customer.First().CustomerName,
                Debt = R2(debt),
                OldestOpenDate = open.Min(o => o.Date),
            };
            foreach (var (date, amount) in open)
            {
                var age = (today - date.Date).Days;
                if (age <= 30) row.Age0To30 += amount;
                else if (age <= 60) row.Age31To60 += amount;
                else if (age <= 90) row.Age61To90 += amount;
                else row.Age90Plus += amount;
            }
            rows.Add(row);
        }

        return new StoreCustomerDebtReportResponse
        {
            TotalDebt = R2(rows.Sum(r => r.Debt)),
            TotalOver30 = R2(rows.Sum(r => r.Age31To60 + r.Age61To90 + r.Age90Plus)),
            Customers = rows.OrderByDescending(r => r.Age90Plus + r.Age61To90).ThenByDescending(r => r.Debt).ToList(),
        };
    }
}
