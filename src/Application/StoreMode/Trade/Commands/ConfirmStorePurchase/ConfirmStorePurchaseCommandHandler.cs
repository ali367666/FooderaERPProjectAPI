using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.StoreMode.Trade.Commands.ConfirmStorePurchase;

public class ConfirmStorePurchaseCommandHandler : StorePurchasesHandlerBase, IRequestHandler<ConfirmStorePurchaseCommand, StorePurchaseResponse>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly StorePaymentService _payments;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public ConfirmStorePurchaseCommandHandler(
        IStoreTradeRepository trade, IStoreRepository store, ICurrentUserService currentUser, IUnitOfWork unitOfWork, StorePaymentService payments, Application.StoreMode.Access.StoreAccessService access)
        : base(trade, store)
    {
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _payments = payments;
        _access = access;
    }

    public async Task<StorePurchaseResponse> Handle(ConfirmStorePurchaseCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var userId = _currentUser.UserId;

        var purchase = await _trade.GetPurchaseAsync(command.Id, companyId, ct) ?? throw new NotFoundException("Alış tapılmadı.");
        await _access.EnsureWarehouseAsync(purchase.WarehouseId, ct);
        if (purchase.Status != StorePurchaseStatus.Draft)
            throw new BadRequestException("Yalnız qaralama alışı təsdiq etmək olar.");
        if (purchase.Lines.Count == 0)
            throw new BadRequestException("Alışın sətri yoxdur.");

        var paymentRequest = command.Request?.Payment;
        if (paymentRequest is not null && paymentRequest.Amount > purchase.Total)
            throw new BadRequestException("Ödəniş alışın məbləğindən çox ola bilməz.");

        // IMEI / serial units must be complete and new.
        var serialByLine = new Dictionary<int, List<string>>();
        foreach (var line in purchase.Lines.Where(l => l.StoreProduct.TracksSerial))
        {
            var serials = (line.SerialNumbers ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            if (line.Quantity != Math.Floor(line.Quantity) || serials.Count != (int)line.Quantity)
                throw new BadRequestException($"\"{line.StoreProduct.Name}\" üçün {line.Quantity:0.##} ədəd IMEI/serial nömrəsi yazılmalıdır (yazılıb: {serials.Count}).");
            serialByLine[line.Id] = serials;
        }
        var allSerials = serialByLine.Values.SelectMany(s => s).ToList();
        if (allSerials.Count != allSerials.Distinct().Count())
            throw new BadRequestException("Eyni IMEI/serial nömrəsi iki dəfə yazılıb.");
        if (allSerials.Count > 0 && (await _store.FindSerialUnitsAsync(companyId, allSerials, ct)) is { Count: > 0 } clash)
            throw new BadRequestException($"\"{clash[0].SerialNumber}\" nömrəsi artıq sistemdə var.");

        var supplier = purchase.StoreSupplier;
        var now = DateTime.UtcNow;

        await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            foreach (var group in purchase.Lines.GroupBy(l => l.StoreProductId))
            {
                var product = group.First().StoreProduct;
                var quantity = group.Sum(l => l.Quantity);
                var cost = group.Sum(l => l.Quantity * l.NetUnitCost);

                // Weighted average cost over everything in stock; with nothing on hand it is this purchase's price.
                var onHand = Math.Max(0, await _store.GetTotalQuantityAsync(companyId, product.Id, ct));
                var oldPurchasePrice = product.PurchasePrice;
                product.AverageCost = onHand > 0 && product.AverageCost > 0
                    ? Math.Round((onHand * product.AverageCost + cost) / (onHand + quantity), 4, MidpointRounding.AwayFromZero)
                    : Math.Round(cost / quantity, 4, MidpointRounding.AwayFromZero);

                var lastCost = group.Last().NetUnitCost;
                if (lastCost != oldPurchasePrice)
                {
                    product.PurchasePrice = R2(lastCost);
                    await _trade.AddPriceHistoryAsync(new StorePriceHistory
                    {
                        CompanyId = companyId,
                        StoreProductId = product.Id,
                        PriceType = StorePriceType.Purchase,
                        OldPrice = oldPurchasePrice,
                        NewPrice = product.PurchasePrice,
                        Reason = $"Alış {purchase.DocumentNo}",
                        CreatedByUserId = userId,
                    }, ct);
                }

                var balance = await _store.GetOrCreateBalanceAsync(companyId, purchase.WarehouseId, product.Id, ct);
                var before = balance.Quantity;
                balance.Quantity += quantity;
                await _store.AddMovementAsync(new StoreStockMovement
                {
                    CompanyId = companyId,
                    WarehouseId = purchase.WarehouseId,
                    StoreProductId = product.Id,
                    Type = StoreStockMovementType.Purchase,
                    Quantity = quantity,
                    BalanceBefore = before,
                    BalanceAfter = balance.Quantity,
                    UnitCost = Math.Round(cost / quantity, 4, MidpointRounding.AwayFromZero),
                    DocumentType = "Purchase",
                    DocumentId = purchase.Id,
                    DocumentNo = purchase.DocumentNo,
                    CreatedByUserId = userId,
                }, ct);
            }

            foreach (var (lineId, serials) in serialByLine)
            {
                var line = purchase.Lines.First(l => l.Id == lineId);
                foreach (var serial in serials)
                {
                    var unit = new StoreSerialUnit
                    {
                        CompanyId = companyId,
                        StoreProductId = line.StoreProductId,
                        SerialNumber = serial,
                        WarehouseId = purchase.WarehouseId,
                        Status = StoreSerialStatus.InStock,
                        CreatedByUserId = userId,
                    };
                    unit.Events.Add(new StoreSerialEvent
                    {
                        Type = StoreSerialEventType.Received,
                        WarehouseId = purchase.WarehouseId,
                        DocumentType = "Purchase",
                        DocumentId = purchase.Id,
                        DocumentNo = purchase.DocumentNo,
                        CreatedByUserId = userId,
                    });
                    await _store.AddSerialUnitAsync(unit, ct);
                }
            }

            purchase.Status = StorePurchaseStatus.Confirmed;
            purchase.ConfirmedAtUtc = now;
            purchase.ConfirmedByUserId = userId;

            await _trade.AddLedgerEntryAsync(new StoreLedgerEntry
            {
                CompanyId = companyId,
                PartyType = StoreLedgerPartyType.Supplier,
                PartyId = supplier.Id,
                Type = StoreLedgerEntryType.Purchase,
                Amount = purchase.Total,
                EntryDate = purchase.PurchaseDate,
                DocumentType = "Purchase",
                DocumentId = purchase.Id,
                DocumentNo = purchase.DocumentNo,
                Note = purchase.SupplierInvoiceNo,
                CreatedByUserId = userId,
            }, ct);
            await _trade.SaveChangesAsync(ct);

            if (paymentRequest is { Amount: > 0 })
            {
                await _payments.CreateAsync(
                    supplier, paymentRequest.Amount, paymentRequest.Method, null, paymentRequest.Reference,
                    $"Alış {purchase.DocumentNo} üçün", null, purchase.Id, ct);
                await _trade.SaveChangesAsync(ct);
            }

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
