using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.StoreMode.Trade.Commands.CancelStorePurchase;

public class CancelStorePurchaseCommandHandler : StorePurchasesHandlerBase, IRequestHandler<CancelStorePurchaseCommand, StorePurchaseResponse>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public CancelStorePurchaseCommandHandler(
        IStoreTradeRepository trade, IStoreRepository store, ICurrentUserService currentUser, IUnitOfWork unitOfWork, Application.StoreMode.Access.StoreAccessService access)
        : base(trade, store)
    {
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _access = access;
    }

    public async Task<StorePurchaseResponse> Handle(CancelStorePurchaseCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var userId = _currentUser.UserId;
        var reason = command.Request.Reason?.Trim();
        if (string.IsNullOrWhiteSpace(reason))
            throw new BadRequestException("Ləğv səbəbi yazılmalıdır.");

        var purchase = await _trade.GetPurchaseAsync(command.Id, companyId, ct) ?? throw new NotFoundException("Alış tapılmadı.");
        await _access.EnsureWarehouseAsync(purchase.WarehouseId, ct);
        if (purchase.Status == StorePurchaseStatus.Cancelled)
            throw new BadRequestException("Bu alış artıq ləğv edilib.");

        if (purchase.Status == StorePurchaseStatus.Confirmed)
        {
            var paid = (await _trade.GetPaidByPurchaseAsync(new[] { purchase.Id }, ct)).GetValueOrDefault(purchase.Id);
            if (paid > 0)
                throw new BadRequestException("Bu alışa ödəniş yazılıb; ləğv etmək olmur.");
            if ((await _trade.GetReturnsForPurchaseAsync(purchase.Id, ct)).Count > 0)
                throw new BadRequestException("Bu alışdan təchizatçıya mal qaytarılıb; ləğv etmək olmur.");

            await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);
            try
            {
                // The goods must still be there: part of them may already have been sold.
                foreach (var group in purchase.Lines.GroupBy(l => l.StoreProductId))
                {
                    var needed = group.Sum(l => l.Quantity);
                    var balance = await _store.GetOrCreateBalanceAsync(companyId, purchase.WarehouseId, group.Key, ct);
                    if (balance.Quantity < needed)
                        throw new BadRequestException(
                            $"\"{group.First().StoreProduct.Name}\" anbarda kifayət qədər yoxdur (lazımdır: {needed}, var: {balance.Quantity}); alışı ləğv etmək olmur.");

                    var before = balance.Quantity;
                    balance.Quantity -= needed;
                    await _store.AddMovementAsync(new StoreStockMovement
                    {
                        CompanyId = companyId,
                        WarehouseId = purchase.WarehouseId,
                        StoreProductId = group.Key,
                        Type = StoreStockMovementType.PurchaseReturn,
                        Quantity = -needed,
                        BalanceBefore = before,
                        BalanceAfter = balance.Quantity,
                        UnitCost = group.First().NetUnitCost,
                        DocumentType = "Purchase",
                        DocumentId = purchase.Id,
                        DocumentNo = purchase.DocumentNo,
                        Reason = $"Alış ləğvi: {reason}",
                        CreatedByUserId = userId,
                    }, ct);
                }

                var lineSerials = purchase.Lines.Where(l => l.StoreProduct.TracksSerial)
                    .SelectMany(l => (l.SerialNumbers ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    .ToList();
                if (lineSerials.Count > 0)
                {
                    foreach (var unit in await _store.FindSerialUnitsAsync(companyId, lineSerials, ct))
                    {
                        if (unit.Status != StoreSerialStatus.InStock)
                            throw new BadRequestException($"\"{unit.SerialNumber}\" artıq satılıb; alışı ləğv etmək olmur.");
                        unit.Status = StoreSerialStatus.WrittenOff;
                        unit.WarehouseId = null;
                        await _store.AddSerialEventAsync(new StoreSerialEvent
                        {
                            StoreSerialUnitId = unit.Id,
                            Type = StoreSerialEventType.WrittenOff,
                            WarehouseId = purchase.WarehouseId,
                            DocumentType = "Purchase",
                            DocumentId = purchase.Id,
                            DocumentNo = purchase.DocumentNo,
                            Note = $"Alış ləğvi: {reason}",
                            CreatedByUserId = userId,
                        }, ct);
                    }
                }

                await _trade.AddLedgerEntryAsync(new StoreLedgerEntry
                {
                    CompanyId = companyId,
                    PartyType = StoreLedgerPartyType.Supplier,
                    PartyId = purchase.StoreSupplierId,
                    Type = StoreLedgerEntryType.PurchaseCancel,
                    Amount = -purchase.Total,
                    DocumentType = "Purchase",
                    DocumentId = purchase.Id,
                    DocumentNo = purchase.DocumentNo,
                    Note = $"Ləğv: {reason}",
                    CreatedByUserId = userId,
                }, ct);

                purchase.Status = StorePurchaseStatus.Cancelled;
                purchase.CancelledAtUtc = DateTime.UtcNow;
                purchase.CancelledByUserId = userId;
                purchase.CancelReason = reason;
                await _trade.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync(ct);
                throw new BadRequestException("Stok başqa əməliyyatla dəyişdi. Yenidən cəhd edin.");
            }
            catch
            {
                await transaction.RollbackAsync(ct);
                throw;
            }
        }
        else
        {
            // A draft changed nothing, so cancelling it changes nothing either.
            purchase.Status = StorePurchaseStatus.Cancelled;
            purchase.CancelledAtUtc = DateTime.UtcNow;
            purchase.CancelledByUserId = userId;
            purchase.CancelReason = reason;
            await _trade.SaveChangesAsync(ct);
        }

        return await MapAsync(purchase, ct);
    }
}
