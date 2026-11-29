using Application.StoreMode.Customers.Queries.GetStoreCustomerStatement;
using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using Domain.Entities.StoreMode;
using Domain.Enums;

namespace Application.StoreMode.Customers;

/// <summary>What the handlers split from this feature share.</summary>
public abstract class StoreCustomersHandlerBase
{
    protected readonly IStoreCustomerRepository _customers;
    protected readonly IStoreTradeRepository _trade;
    protected readonly IStoreRepository _store;
    protected readonly ICurrentUserService _currentUser;
    protected readonly StoreBonusExpiryService _bonusExpiry;

    protected StoreCustomersHandlerBase(
        IStoreCustomerRepository customers, IStoreTradeRepository trade, IStoreRepository store, ICurrentUserService currentUser, StoreBonusExpiryService bonusExpiry)
    {
        _customers = customers;
        _trade = trade;
        _store = store;
        _currentUser = currentUser;
        _bonusExpiry = bonusExpiry;
    }

    protected static decimal R2(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    // The screen shows the percent the customer really earns: their own one when the admin set it, else the company's normal percent.
    // (The editable override field itself stays with those who may adjust bonus.)
    protected StoreCustomerResponse Map(StoreCustomer c, decimal debt, decimal bonus, decimal shownPercent) => new()
    {
        Id = c.Id,
        Code = c.Code,
        Name = c.Name,
        Phone = c.Phone,
        Email = c.Email,
        Note = c.Note,
        CreditLimit = c.CreditLimit,
        BonusPercentOverride = _currentUser.HasPermission(Domain.Constants.AppPermissions.StoreBonusAdjust) ? c.BonusPercentOverride : null,
        BonusPercentShown = c.BonusPercentOverride ?? shownPercent,
        IsActive = c.IsActive,
        Debt = debt,
        BonusBalance = bonus,
        CreditAvailable = Math.Max(0, c.CreditLimit - Math.Max(0, debt)),
    };

    protected async Task<StoreCustomerResponse> MapOneAsync(StoreCustomer c, CancellationToken ct)
    {
        await _bonusExpiry.ExpireAsync(_currentUser.CompanyId, c.Id, ct);
        return Map(
            c,
            await _trade.GetLedgerBalanceAsync(_currentUser.CompanyId, StoreLedgerPartyType.Customer, c.Id, ct),
            await _customers.GetBonusBalanceAsync(_currentUser.CompanyId, c.Id, ct),
            (await _store.GetOrCreateSettingsAsync(_currentUser.CompanyId, ct)).BonusEarnPercent);
    }

    protected async Task<StoreCustomerStatementResponse> StatementAsync(GetStoreCustomerStatementQuery query, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var customer = await _customers.GetCustomerAsync(query.CustomerId, companyId, ct) ?? throw new NotFoundException("Müştəri tapılmadı.");

        DateTime? fromUtc = query.From is { } f ? ReportPeriodResolver.StoreFromUtc(f) : null;
        DateTime? toUtc = query.To is { } t ? ReportPeriodResolver.StoreToUtc(t) : null;

        var debtOpening = fromUtc is { } from
            ? await _trade.GetLedgerBalanceBeforeAsync(companyId, StoreLedgerPartyType.Customer, customer.Id, from, ct)
            : 0m;
        var debtRows = await _trade.GetLedgerAsync(companyId, StoreLedgerPartyType.Customer, customer.Id, fromUtc, toUtc, ct);
        var runningDebt = debtOpening;
        var debtEntries = debtRows.Select(e =>
        {
            runningDebt += e.Amount;
            return new StoreLedgerEntryResponse
            {
                Id = e.Id,
                EntryDate = e.EntryDate,
                Type = e.Type,
                TypeName = e.Type.ToString(),
                Amount = e.Amount,
                RunningBalance = runningDebt,
                DocumentType = e.DocumentType,
                DocumentId = e.DocumentId,
                DocumentNo = e.DocumentNo,
                Note = e.Note,
            };
        }).ToList();

        var bonusRows = await _customers.GetBonusEntriesAsync(companyId, customer.Id, fromUtc, toUtc, ct);
        var runningBonus = 0m;
        if (fromUtc is { } bf)
            runningBonus = (await _customers.GetBonusEntriesAsync(companyId, customer.Id, null, bf, ct)).Sum(e => e.Amount);
        var bonusEntries = bonusRows.Select(e =>
        {
            runningBonus += e.Amount;
            return new StoreBonusEntryResponse
            {
                Id = e.Id,
                CreatedAtUtc = e.CreatedAtUtc,
                Type = e.Type,
                TypeName = e.Type.ToString(),
                Amount = e.Amount,
                RunningBalance = runningBonus,
                DocumentNo = e.DocumentNo,
                Note = e.Note,
            };
        }).ToList();

        var payments = (await _customers.GetCustomerPaymentsAsync(companyId, customer.Id, ct))
            .Where(p => (fromUtc == null || p.CreatedAtUtc >= fromUtc) && (toUtc == null || p.CreatedAtUtc < toUtc))
            .Select(p => new StoreCustomerPaymentResponse
            {
                Id = p.Id,
                DocumentNo = p.DocumentNo,
                CreatedAtUtc = p.CreatedAtUtc,
                Amount = p.Amount,
                Method = p.Method,
                Reference = p.Reference,
                Note = p.Note,
                IsReversed = p.ReversedAtUtc != null,
                ReverseReason = p.ReverseReason,
            }).ToList();

        return new StoreCustomerStatementResponse
        {
            Customer = await MapOneAsync(customer, ct),
            DebtEntries = debtEntries,
            BonusEntries = bonusEntries,
            Payments = payments,
        };
    }
}
