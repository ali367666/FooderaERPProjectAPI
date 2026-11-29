using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Trade.Queries.GetStoreSupplierDebtReport;

public class GetStoreSupplierDebtReportQueryHandler : StoreSuppliersHandlerBase, IRequestHandler<GetStoreSupplierDebtReportQuery, StoreSupplierDebtReportResponse>
{
    private readonly IStoreTradeRepository _trade;
    private readonly ICurrentUserService _currentUser;
    private readonly StorePaymentService _payments;

    public GetStoreSupplierDebtReportQueryHandler(
        IStoreTradeRepository trade, ICurrentUserService currentUser, StorePaymentService payments)
    {
        _trade = trade;
        _currentUser = currentUser;
        _payments = payments;
    }

    /// <summary>Who we owe, how much of it is overdue (aging) and the unpaid purchases behind it.</summary>
    public async Task<StoreSupplierDebtReportResponse> Handle(GetStoreSupplierDebtReportQuery query, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var suppliers = await _trade.GetSuppliersAsync(companyId, true, ct);
        var balances = await _trade.GetLedgerBalancesAsync(companyId, StoreLedgerPartyType.Supplier, ct);
        var (purchases, paid, returned) = await _payments.LoadOpenAsync(companyId, null, ct);
        var today = DateTime.UtcNow.Date;

        var rows = new List<StoreSupplierDebtResponse>();
        foreach (var s in suppliers)
        {
            var balance = balances.GetValueOrDefault(s.Id);
            var open = purchases.Where(p => p.StoreSupplierId == s.Id)
                .Select(p => (Purchase: p, Open: StorePaymentService.Outstanding(p, paid, returned)))
                .Where(x => x.Open > 0)
                .ToList();
            if (balance == 0 && open.Count == 0)
                continue;

            var row = new StoreSupplierDebtResponse { SupplierId = s.Id, SupplierName = s.Name, Balance = balance, Advance = Math.Max(0, -balance) };
            foreach (var (p, amount) in open)
            {
                var due = (p.DueDate ?? p.PurchaseDate.AddDays(s.PaymentTermDays)).Date;
                var days = (today - due).Days;
                if (days <= 0) row.NotDue += amount;
                else if (days <= 30) row.Overdue1To30 += amount;
                else if (days <= 60) row.Overdue31To60 += amount;
                else if (days <= 90) row.Overdue61To90 += amount;
                else row.Overdue90Plus += amount;

                row.OpenPurchases.Add(new StoreOpenPurchaseResponse
                {
                    PurchaseId = p.Id,
                    DocumentNo = p.DocumentNo,
                    SupplierInvoiceNo = p.SupplierInvoiceNo,
                    PurchaseDate = p.PurchaseDate,
                    DueDate = due,
                    Total = p.Total,
                    Paid = paid.GetValueOrDefault(p.Id),
                    Returned = returned.GetValueOrDefault(p.Id),
                    Outstanding = amount,
                    DaysOverdue = Math.Max(0, days),
                });
            }

            var payments = await _trade.GetSupplierPaymentsAsync(companyId, s.Id, ct);
            row.LastPaymentDate = payments.Select(p => (DateTime?)p.PaymentDate).FirstOrDefault();
            rows.Add(row);
        }

        return new StoreSupplierDebtReportResponse
        {
            TotalOwed = rows.Sum(r => Math.Max(0, r.Balance)),
            TotalOverdue = rows.Sum(r => r.TotalOverdue),
            TotalAdvance = rows.Sum(r => r.Advance),
            Suppliers = rows.OrderByDescending(r => r.TotalOverdue).ThenByDescending(r => r.Balance).ToList(),
        };
    }
}
