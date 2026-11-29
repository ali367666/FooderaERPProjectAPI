using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Notifications;
using Domain.Constants;
using Domain.Entities.StoreMode;
using Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.StoreMode.WarehouseOps.Commands.ShipStoreTransfer;

public class ShipStoreTransferCommandHandler : StoreTransfersHandlerBase, IRequestHandler<ShipStoreTransferCommand, StoreTransferResponse>
{
    private readonly IStoreWarehouseOpsRepository _ops;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly StoreNotifier _notifier;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public ShipStoreTransferCommandHandler(
        IStoreWarehouseOpsRepository ops, IStoreRepository store, ICurrentUserService currentUser, IUnitOfWork unitOfWork, StoreNotifier notifier, Application.StoreMode.Access.StoreAccessService access)
        : base(store)
    {
        _ops = ops;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _notifier = notifier;
        _access = access;
    }

    /// <summary>Shipping takes the goods out of the source warehouse; they are in transit until received.</summary>
    public async Task<StoreTransferResponse> Handle(ShipStoreTransferCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var userId = _currentUser.UserId;

        var transfer = await _ops.GetTransferAsync(command.Id, companyId, ct) ?? throw new NotFoundException("Transfer tapılmadı.");
        await _access.EnsureAnyWarehouseAsync(ct, transfer.FromWarehouseId, transfer.ToWarehouseId);
        if (transfer.Status is not (StoreTransferStatus.Draft or StoreTransferStatus.Pending))
            throw new BadRequestException("Bu transfer artıq göndərilib və ya ləğv edilib.");
        if (transfer.Lines.Count == 0)
            throw new BadRequestException("Transferin sətri yoxdur.");

        var serialByLine = new Dictionary<int, List<StoreSerialUnit>>();
        foreach (var line in transfer.Lines.Where(l => l.StoreProduct.TracksSerial))
        {
            var serials = Split(line.SerialNumbers);
            if (line.Quantity != Math.Floor(line.Quantity) || serials.Count != (int)line.Quantity)
                throw new BadRequestException($"\"{line.StoreProduct.Name}\" üçün {line.Quantity:0.##} ədəd IMEI/serial seçilməlidir (seçilib: {serials.Count}).");
            var units = await _store.FindSerialUnitsAsync(companyId, serials, ct);
            foreach (var serial in serials)
            {
                var unit = units.FirstOrDefault(u => u.SerialNumber == serial);
                if (unit is null || unit.StoreProductId != line.StoreProductId
                    || unit.Status != StoreSerialStatus.InStock || unit.WarehouseId != transfer.FromWarehouseId)
                    throw new BadRequestException($"\"{serial}\" göndərən anbarda stokda deyil.");
            }
            serialByLine[line.Id] = units;
        }

        await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            foreach (var line in transfer.Lines)
            {
                var balance = await _store.GetOrCreateBalanceAsync(companyId, transfer.FromWarehouseId, line.StoreProductId, ct);
                if (balance.Quantity < line.Quantity)
                    throw new BadRequestException(
                        $"\"{line.StoreProduct.Name}\" göndərən anbarda kifayət qədər yoxdur (lazımdır: {line.Quantity}, var: {balance.Quantity}).");

                var before = balance.Quantity;
                balance.Quantity -= line.Quantity;
                line.ShippedQuantity = line.Quantity;
                line.UnitCost = line.StoreProduct.AverageCost > 0 ? line.StoreProduct.AverageCost : line.StoreProduct.PurchasePrice;

                var outMovement = new StoreStockMovement
                {
                    CompanyId = companyId,
                    WarehouseId = transfer.FromWarehouseId,
                    StoreProductId = line.StoreProductId,
                    Type = StoreStockMovementType.TransferOut,
                    Quantity = -line.Quantity,
                    BalanceBefore = before,
                    BalanceAfter = balance.Quantity,
                    UnitCost = line.UnitCost,
                    DocumentType = "Transfer",
                    DocumentId = transfer.Id,
                    DocumentNo = transfer.DocumentNo,
                    Reason = $"→ {transfer.ToWarehouse.Name}",
                    CreatedByUserId = userId,
                };
                await _store.AddMovementAsync(outMovement, ct);

                // With FIFO / LIFO the goods that left cost what their layers cost; the receiving warehouse gets them at that cost.
                line.UnitCost = outMovement.UnitCost;

                if (serialByLine.TryGetValue(line.Id, out var units))
                    foreach (var unit in units)
                    {
                        unit.Status = StoreSerialStatus.InTransit;
                        unit.WarehouseId = null;
                        await _store.AddSerialEventAsync(new StoreSerialEvent
                        {
                            StoreSerialUnitId = unit.Id,
                            Type = StoreSerialEventType.TransferOut,
                            WarehouseId = transfer.FromWarehouseId,
                            DocumentType = "Transfer",
                            DocumentId = transfer.Id,
                            DocumentNo = transfer.DocumentNo,
                            Note = $"→ {transfer.ToWarehouse.Name}",
                            CreatedByUserId = userId,
                        }, ct);
                    }
            }

            transfer.Status = StoreTransferStatus.Shipped;
            transfer.ShippedAtUtc = DateTime.UtcNow;
            transfer.ShippedByUserId = userId;
            await _ops.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            await _notifier.NotifyHoldersAsync(
                AppPermissions.StoreTransferReceive, "Transfer göndərildi",
                $"{transfer.DocumentNo}: {transfer.FromWarehouse.Name} → {transfer.ToWarehouse.Name} ({transfer.Lines.Count} sətir) yoldadır.",
                "StoreTransfer", transfer.Id, "StoreTransfer", ct);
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

        return await MapAsync(transfer, true, ct);
    }
}
