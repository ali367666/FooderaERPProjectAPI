using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Trade;
using Domain.Entities.StoreMode;
using Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.StoreMode.Corrections.Commands.ReopenStorePurchase;

/// <summary>
/// Takes a confirmed purchase back to a draft: the goods leave the stock and the supplier's balance shrinks, as if it was never confirmed.
/// The draft is then edited (supplier, date, lines) and confirmed again the usual way.
/// </summary>
public class ReopenStorePurchaseCommandHandler : StorePurchasesHandlerBase, IRequestHandler<ReopenStorePurchaseCommand, StorePurchaseResponse>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICompanySettingsRepository _companySettings;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public ReopenStorePurchaseCommandHandler(
        IStoreTradeRepository trade, IStoreRepository store, ICurrentUserService currentUser, IUnitOfWork unitOfWork,
        ICompanySettingsRepository companySettings, Application.StoreMode.Access.StoreAccessService access)
        : base(trade, store)
    {
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _companySettings = companySettings;
        _access = access;
    }

    public async Task<StorePurchaseResponse> Handle(ReopenStorePurchaseCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var userId = _currentUser.UserId;
        var reason = await StoreCorrectionGuard.EnsureAsync(_companySettings, companyId, command.Request.Reason, ct);

        var purchase = await _trade.GetPurchaseAsync(command.Id, companyId, ct) ?? throw new NotFoundException("Alış tapılmadı.");
        await _access.EnsureWarehouseAsync(purchase.WarehouseId, ct);
        if (purchase.Status != StorePurchaseStatus.Confirmed)
            throw new BadRequestException("Yalnız təsdiqlənmiş alışı düzəlişə açmaq olar.");
        if (purchase.Lines.Any(l => l.StoreProduct.TracksSerial))
            throw new BadRequestException("IMEI/serial izlənən məhsullu alış düzəlişə açılmır; ləğv edib yenidən yazın.");

        var paid = (await _trade.GetPaidByPurchaseAsync(new[] { purchase.Id }, ct)).GetValueOrDefault(purchase.Id);
        if (paid > 0)
            throw new BadRequestException("Bu alışa ödəniş yazılıb; əvvəlcə ödənişi geri qaytarın.");
        if ((await _trade.GetReturnsForPurchaseAsync(purchase.Id, ct)).Count > 0)
            throw new BadRequestException("Bu alışdan təchizatçıya mal qaytarılıb; düzəlişə açmaq olmur.");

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
                        $"\"{group.First().StoreProduct.Name}\" anbarda kifayət qədər yoxdur (lazımdır: {needed}, var: {balance.Quantity}); alış düzəlişə açılmır.");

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
                    Reason = $"Alış düzəlişi: {reason}",
                    CreatedByUserId = userId,
                }, ct);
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
                Note = $"Düzəliş üçün açıldı: {reason}",
                CreatedByUserId = userId,
            }, ct);

            purchase.Status = StorePurchaseStatus.Draft;
            purchase.ConfirmedAtUtc = null;
            purchase.ConfirmedByUserId = null;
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

        return await MapAsync(purchase, ct);
    }
}
