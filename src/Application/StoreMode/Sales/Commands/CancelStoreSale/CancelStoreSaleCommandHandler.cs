using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Approvals;
using Domain.Constants;
using Domain.Entities.StoreMode;
using Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.StoreMode.Sales.Commands.CancelStoreSale;

public class CancelStoreSaleCommandHandler : IRequestHandler<CancelStoreSaleCommand, StoreSaleResponse>
{
    private readonly IStoreRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly StoreSaleProcessor _processor;
    private readonly StoreApprovalService _approvals;
    private readonly IStoreCustomerRepository _customers;
    private readonly IStoreTradeRepository _trade;
    private readonly ICompanySettingsRepository _companySettings;

    public CancelStoreSaleCommandHandler(
        IStoreRepository repository, ICurrentUserService currentUser, StoreSaleProcessor processor, StoreApprovalService approvals, IStoreCustomerRepository customers, IStoreTradeRepository trade, ICompanySettingsRepository companySettings)
    {
        _repository = repository;
        _currentUser = currentUser;
        _processor = processor;
        _approvals = approvals;
        _customers = customers;
        _trade = trade;
        _companySettings = companySettings;
    }

    public async Task<StoreSaleResponse> Handle(CancelStoreSaleCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var userId = _currentUser.UserId;
        var reason = command.Request.Reason?.Trim();

        if (string.IsNullOrWhiteSpace(reason))
            throw new BadRequestException("Ləğv səbəbi yazılmalıdır.");

        // The platform SuperAdmin can close changing sales for a company altogether.
        if ((await _companySettings.GetByCompanyIdAsync(companyId, ct))?.SalesEditLocked == true)
            throw new BadRequestException("Bu şirkətdə satışların dəyişdirilməsi (ləğvi) bağlıdır. Yalnız SuperAdmin açıb bağlaya bilər.");

        var sale = await _repository.GetSaleAsync(command.Id, companyId, ct)
            ?? throw new NotFoundException("Satış tapılmadı.");
        if (sale.Status != StoreSaleStatus.Completed)
            throw new BadRequestException("Bu satış artıq ləğv edilib.");
        if ((await _repository.GetReturnsForSaleAsync(sale.Id, ct)).Count > 0)
            throw new BadRequestException("Bu satışdan geri qaytarma olub; ləğv etmək olmaz.");

        var shift = await _repository.GetShiftAsync(sale.StoreCashShiftId, companyId, ct)
            ?? throw new NotFoundException("Satışın növbəsi tapılmadı.");
        if (shift.Status != StoreShiftStatus.Open)
            throw new BadRequestException("Növbə bağlanıb; satışı ləğv etmək olmur, geri qaytarma ilə düzəldin.");

        // A cashier without the cancel permission needs a manager.
        var approverId = await _approvals.RequireAsync(AppPermissions.StoreSaleCancel, command.Request.Approval, "satışı ləğv etmək", ct);

        foreach (var group in sale.Lines.GroupBy(l => l.StoreProductId))
        {
            var balance = await _repository.GetOrCreateBalanceAsync(companyId, sale.WarehouseId, group.Key, ct);
            var quantity = group.Sum(l => l.Quantity);
            var before = balance.Quantity;
            balance.Quantity += quantity;

            await _repository.AddMovementAsync(new StoreStockMovement
            {
                CompanyId = companyId,
                WarehouseId = sale.WarehouseId,
                StoreProductId = group.Key,
                Type = StoreStockMovementType.SaleCancel,
                Quantity = quantity,
                BalanceBefore = before,
                BalanceAfter = balance.Quantity,
                UnitCost = group.First().UnitCost,
                DocumentType = "Sale",
                DocumentId = sale.Id,
                DocumentNo = sale.DocumentNo,
                Reason = reason,
                CreatedByUserId = userId,
            }, ct);
        }

        // Serial / IMEI units go back on the shelf.
        var units = await _repository.GetSerialUnitsForSaleLinesAsync(sale.Lines.Select(l => l.Id).ToList(), ct);
        foreach (var unit in units)
        {
            unit.Status = StoreSerialStatus.InStock;
            unit.WarehouseId = sale.WarehouseId;
            unit.StoreSaleLineId = null;
            unit.SoldAtUtc = null;
            await _repository.AddSerialEventAsync(new StoreSerialEvent
            {
                StoreSerialUnitId = unit.Id,
                Type = StoreSerialEventType.Returned,
                WarehouseId = sale.WarehouseId,
                DocumentType = "Sale",
                DocumentId = sale.Id,
                DocumentNo = sale.DocumentNo,
                Note = $"Satış ləğvi: {reason}",
                CreatedByUserId = userId,
            }, ct);
        }

        // What the sale did to the customer's account is undone: debt, bonus spent and bonus earned.
        if (sale.StoreCustomerId is { } customerId)
        {
            if (sale.DebtAmount > 0)
                await _trade.AddLedgerEntryAsync(new StoreLedgerEntry
                {
                    CompanyId = companyId,
                    PartyType = StoreLedgerPartyType.Customer,
                    PartyId = customerId,
                    Type = StoreLedgerEntryType.SaleReturnCredit,
                    Amount = -sale.DebtAmount,
                    DocumentType = "Sale",
                    DocumentId = sale.Id,
                    DocumentNo = sale.DocumentNo,
                    Note = $"Satış ləğvi: {reason}",
                    CreatedByUserId = userId,
                }, ct);
            if (sale.BonusSpent > 0)
                await _customers.AddBonusEntryAsync(new StoreBonusEntry
                {
                    CompanyId = companyId,
                    StoreCustomerId = customerId,
                    Type = StoreBonusEntryType.Refund,
                    Amount = sale.BonusSpent,
                    DocumentType = "Sale",
                    DocumentId = sale.Id,
                    DocumentNo = sale.DocumentNo,
                    Note = $"Satış ləğvi: {reason}",
                    CreatedByUserId = userId,
                }, ct);
            if (sale.BonusEarned > 0)
                await _customers.AddBonusEntryAsync(new StoreBonusEntry
                {
                    CompanyId = companyId,
                    StoreCustomerId = customerId,
                    Type = StoreBonusEntryType.Reversal,
                    Amount = -sale.BonusEarned,
                    DocumentType = "Sale",
                    DocumentId = sale.Id,
                    DocumentNo = sale.DocumentNo,
                    Note = $"Satış ləğvi: {reason}",
                    CreatedByUserId = userId,
                }, ct);
        }

        sale.Status = StoreSaleStatus.Cancelled;
        sale.CancelledAtUtc = DateTime.UtcNow;
        sale.CancelledByUserId = userId;
        sale.CancelReason = reason;

        if (approverId is { } approver)
            await _approvals.LogAsync("SaleCancel", "Sale", sale.Id, sale.DocumentNo, approver, command.Request.Approval?.Reason ?? reason, ct);

        try
        {
            await _repository.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BadRequestException("Satış və ya stok başqa əməliyyatla dəyişdi. Yenidən cəhd edin.");
        }

        return await _processor.MapAsync(sale, ct);
    }
}
