using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.StoreMode.Trade.Commands.ReturnStorePurchase;

public class ReturnStorePurchaseCommandHandler : StorePurchasesHandlerBase, IRequestHandler<ReturnStorePurchaseCommand, StorePurchaseResponse>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public ReturnStorePurchaseCommandHandler(
        IStoreTradeRepository trade, IStoreRepository store, ICurrentUserService currentUser, IUnitOfWork unitOfWork, Application.StoreMode.Access.StoreAccessService access)
        : base(trade, store)
    {
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _access = access;
    }

    public async Task<StorePurchaseResponse> Handle(ReturnStorePurchaseCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var userId = _currentUser.UserId;
        var dto = command.Request;

        if (string.IsNullOrWhiteSpace(dto.Reason))
            throw new BadRequestException("Qaytarma səbəbi yazılmalıdır.");
        if (dto.Lines is null || dto.Lines.Count == 0)
            throw new BadRequestException("Qaytarılacaq məhsul seçilməyib.");

        var purchase = await _trade.GetPurchaseAsync(command.Id, companyId, ct) ?? throw new NotFoundException("Alış tapılmadı.");
        await _access.EnsureWarehouseAsync(purchase.WarehouseId, ct);
        if (purchase.Status != StorePurchaseStatus.Confirmed)
            throw new BadRequestException("Qaytarma yalnız təsdiqlənmiş alışdan edilə bilər.");

        var previous = await _trade.GetReturnsForPurchaseAsync(purchase.Id, ct);
        var returnedQty = previous.SelectMany(r => r.Lines).GroupBy(l => l.StorePurchaseLineId).ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));

        var allSerials = dto.Lines.SelectMany(l => l.SerialNumbers ?? new()).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        var serialUnits = allSerials.Count == 0 ? new List<StoreSerialUnit>() : await _store.FindSerialUnitsAsync(companyId, allSerials, ct);

        var lines = new List<(StorePurchaseReturnLine Line, StorePurchaseLine Source, List<StoreSerialUnit> Units)>();
        foreach (var req in dto.Lines)
        {
            var source = purchase.Lines.FirstOrDefault(l => l.Id == req.PurchaseLineId)
                ?? throw new BadRequestException("Seçilmiş sətir bu alışa aid deyil.");
            if (req.Quantity <= 0)
                throw new BadRequestException($"\"{source.StoreProduct.Name}\" üçün miqdar 0-dan böyük olmalıdır.");

            var remaining = source.Quantity - returnedQty.GetValueOrDefault(source.Id);
            if (req.Quantity > remaining)
                throw new BadRequestException($"\"{source.StoreProduct.Name}\" üçün ən çox {remaining} qaytarmaq olar (alınıb: {source.Quantity}).");

            var unitAmount = Math.Round(source.LineTotal / source.Quantity, 4, MidpointRounding.AwayFromZero);
            var amount = req.Quantity == remaining
                ? source.LineTotal - previous.SelectMany(r => r.Lines).Where(l => l.StorePurchaseLineId == source.Id).Sum(l => l.Amount)
                : R2(req.Quantity * unitAmount);

            var units = new List<StoreSerialUnit>();
            var serials = (req.SerialNumbers ?? new()).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
            if (source.StoreProduct.TracksSerial)
            {
                if (req.Quantity != Math.Floor(req.Quantity) || serials.Count != (int)req.Quantity)
                    throw new BadRequestException($"\"{source.StoreProduct.Name}\" üçün {(int)req.Quantity} ədəd IMEI/serial seçilməlidir.");
                foreach (var serial in serials)
                {
                    var unit = serialUnits.FirstOrDefault(u => u.SerialNumber == serial);
                    if (unit is null || unit.StoreProductId != source.StoreProductId
                        || unit.Status != StoreSerialStatus.InStock || unit.WarehouseId != purchase.WarehouseId)
                        throw new BadRequestException($"\"{serial}\" bu anbarda stokda deyil.");
                    units.Add(unit);
                }
            }
            else if (serials.Count > 0)
            {
                throw new BadRequestException($"\"{source.StoreProduct.Name}\" IMEI/serial ilə izlənmir.");
            }

            lines.Add((new StorePurchaseReturnLine
            {
                StorePurchaseLineId = source.Id,
                StoreProductId = source.StoreProductId,
                ProductName = source.StoreProduct.Name,
                Quantity = req.Quantity,
                UnitAmount = unitAmount,
                Amount = amount,
            }, source, units));
        }

        var ret = new StorePurchaseReturn
        {
            CompanyId = companyId,
            DocumentNo = Guid.NewGuid().ToString("N"),
            StorePurchaseId = purchase.Id,
            StoreSupplierId = purchase.StoreSupplierId,
            WarehouseId = purchase.WarehouseId,
            Reason = dto.Reason.Trim(),
            Total = lines.Sum(l => l.Line.Amount),
            CreatedByUserId = userId,
            Lines = lines.Select(l => l.Line).ToList(),
        };

        await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            // The goods must be on the shelf to go back.
            foreach (var group in lines.GroupBy(l => l.Source.StoreProductId))
            {
                var needed = group.Sum(l => l.Line.Quantity);
                var balance = await _store.GetOrCreateBalanceAsync(companyId, purchase.WarehouseId, group.Key, ct);
                if (balance.Quantity < needed)
                    throw new BadRequestException(
                        $"\"{group.First().Source.StoreProduct.Name}\" anbarda kifayət qədər yoxdur (lazımdır: {needed}, var: {balance.Quantity}).");
                balance.Quantity -= needed;
            }

            await _trade.AddPurchaseReturnAsync(ret, ct);
            await _trade.SaveChangesAsync(ct);
            ret.DocumentNo = $"PR-{ret.Id:D7}";

            foreach (var group in lines.GroupBy(l => l.Source.StoreProductId))
            {
                var needed = group.Sum(l => l.Line.Quantity);
                var balance = await _store.GetOrCreateBalanceAsync(companyId, purchase.WarehouseId, group.Key, ct);
                await _store.AddMovementAsync(new StoreStockMovement
                {
                    CompanyId = companyId,
                    WarehouseId = purchase.WarehouseId,
                    StoreProductId = group.Key,
                    Type = StoreStockMovementType.PurchaseReturn,
                    Quantity = -needed,
                    BalanceBefore = balance.Quantity + needed,
                    BalanceAfter = balance.Quantity,
                    UnitCost = group.First().Source.NetUnitCost,
                    DocumentType = "PurchaseReturn",
                    DocumentId = ret.Id,
                    DocumentNo = ret.DocumentNo,
                    Reason = ret.Reason,
                    CreatedByUserId = userId,
                }, ct);
            }

            foreach (var (_, _, units) in lines)
                foreach (var unit in units)
                {
                    unit.Status = StoreSerialStatus.WrittenOff;
                    unit.WarehouseId = null;
                    await _store.AddSerialEventAsync(new StoreSerialEvent
                    {
                        StoreSerialUnitId = unit.Id,
                        Type = StoreSerialEventType.WrittenOff,
                        WarehouseId = purchase.WarehouseId,
                        DocumentType = "PurchaseReturn",
                        DocumentId = ret.Id,
                        DocumentNo = ret.DocumentNo,
                        Note = "Təchizatçıya qaytarıldı",
                        CreatedByUserId = userId,
                    }, ct);
                }

            await _trade.AddLedgerEntryAsync(new StoreLedgerEntry
            {
                CompanyId = companyId,
                PartyType = StoreLedgerPartyType.Supplier,
                PartyId = purchase.StoreSupplierId,
                Type = StoreLedgerEntryType.PurchaseReturn,
                Amount = -ret.Total,
                DocumentType = "PurchaseReturn",
                DocumentId = ret.Id,
                DocumentNo = ret.DocumentNo,
                Note = ret.Reason,
                CreatedByUserId = userId,
            }, ct);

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
