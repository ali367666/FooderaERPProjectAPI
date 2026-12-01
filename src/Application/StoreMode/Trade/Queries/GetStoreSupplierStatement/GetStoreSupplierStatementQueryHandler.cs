using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Trade.Queries.GetStoreSupplierStatement;

public class GetStoreSupplierStatementQueryHandler : StoreSuppliersHandlerBase, IRequestHandler<GetStoreSupplierStatementQuery, StoreSupplierStatementResponse>
{
    private readonly IStoreTradeRepository _trade;
    private readonly ICurrentUserService _currentUser;

    public GetStoreSupplierStatementQueryHandler(IStoreTradeRepository trade, ICurrentUserService currentUser)
    {
        _trade = trade;
        _currentUser = currentUser;
    }

    public async Task<StoreSupplierStatementResponse> Handle(GetStoreSupplierStatementQuery query, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var supplier = await _trade.GetSupplierAsync(query.SupplierId, companyId, ct) ?? throw new NotFoundException("Təchizatçı tapılmadı.");

        DateTime? fromUtc = query.From is { } f ? ReportPeriodResolver.StoreFromUtc(f) : null;
        DateTime? toUtc = query.To is { } t ? ReportPeriodResolver.StoreToUtc(t) : null;

        var opening = fromUtc is { } from
            ? await _trade.GetLedgerBalanceBeforeAsync(companyId, StoreLedgerPartyType.Supplier, supplier.Id, from, ct)
            : 0m;
        var entries = await _trade.GetLedgerAsync(companyId, StoreLedgerPartyType.Supplier, supplier.Id, fromUtc, toUtc, ct);

        var running = opening;
        var rows = new List<StoreLedgerEntryResponse>();
        foreach (var e in entries)
        {
            running += e.Amount;
            rows.Add(new StoreLedgerEntryResponse
            {
                Id = e.Id,
                EntryDate = e.EntryDate,
                Type = e.Type,
                TypeName = e.Type.ToString(),
                Amount = e.Amount,
                RunningBalance = running,
                DocumentType = e.DocumentType,
                DocumentId = e.DocumentId,
                DocumentNo = e.DocumentNo,
                Note = e.Note,
            });
        }

        var payments = (await _trade.GetSupplierPaymentsAsync(companyId, supplier.Id, ct))
            .Where(p => (fromUtc == null || p.PaymentDate >= fromUtc) && (toUtc == null || p.PaymentDate < toUtc))
            .Select(StorePaymentService.Map).ToList();

        return new StoreSupplierStatementResponse
        {
            Supplier = Map(supplier, await _trade.GetLedgerBalanceAsync(companyId, StoreLedgerPartyType.Supplier, supplier.Id, ct)),
            OpeningBalance = opening,
            TotalIncrease = entries.Where(e => e.Amount > 0).Sum(e => e.Amount),
            TotalDecrease = -entries.Where(e => e.Amount < 0).Sum(e => e.Amount),
            ClosingBalance = running,
            Entries = rows,
            Payments = payments,
        };
    }
}
