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

namespace Application.StoreMode.WarehouseOps.Commands.ReceiveStoreTransfer;

public class ReceiveStoreTransferCommandHandler : StoreTransfersHandlerBase, IRequestHandler<ReceiveStoreTransferCommand, StoreTransferResponse>
{
    private readonly IStoreWarehouseOpsRepository _ops;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly StoreNotifier _notifier;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public ReceiveStoreTransferCommandHandler(
        IStoreWarehouseOpsRepository ops, IStoreRepository store, ICurrentUserService currentUser, IUnitOfWork unitOfWork, StoreNotifier notifier, Application.StoreMode.Access.StoreAccessService access)
        : base(store)
    {
        _ops = ops;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _notifier = notifier;
        _access = access;
    }

    /// <summary>Receiving writes the quantity that really arrived into the destination warehouse; the rest stays in transit or is closed as a shortage.</summary>
    public async Task<StoreTransferResponse> Handle(ReceiveStoreTransferCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var userId = _currentUser.UserId;
        var dto = command.Request;

        var transfer = await _ops.GetTransferAsync(command.Id, companyId, ct) ?? throw new NotFoundException("Transfer tapılmadı.");
        await _access.EnsureAnyWarehouseAsync(ct, transfer.FromWarehouseId, transfer.ToWarehouseId);
        if (transfer.Status is not (StoreTransferStatus.Shipped or StoreTransferStatus.PartiallyReceived))
            throw new BadRequestException("Yalnız göndərilmiş transferi qəbul etmək olar.");

        var received = new List<(StoreTransferLine Line, decimal Quantity, List<string> Serials)>();
        foreach (var r in (dto.Lines ?? new()).Where(l => l.Quantity > 0 || (l.SerialNumbers?.Count ?? 0) > 0))
        {
            var line = transfer.Lines.FirstOrDefault(l => l.Id == r.LineId) ?? throw new BadRequestException("Sətir bu transferə aid deyil.");
            var serials = (r.SerialNumbers ?? new()).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
            var quantity = line.StoreProduct.TracksSerial ? serials.Count : r.Quantity;

            if (quantity <= 0)
                continue;
            var open = line.ShippedQuantity - line.ReceivedQuantity;
            if (quantity > open)
                throw new BadRequestException($"\"{line.StoreProduct.Name}\" üçün ən çox {open} qəbul etmək olar.");
            if (line.StoreProduct.Unit == UnitOfMeasure.Piece && quantity != Math.Floor(quantity))
                throw new BadRequestException($"\"{line.StoreProduct.Name}\" ədədlə qəbul edilir, miqdar tam olmalıdır.");

            if (line.StoreProduct.TracksSerial)
            {
                var sent = Split(line.SerialNumbers);
                var already = Split(line.ReceivedSerialNumbers);
                foreach (var s in serials)
                    if (!sent.Contains(s) || already.Contains(s))
                        throw new BadRequestException($"\"{s}\" bu transferdə göndərilməyib və ya artıq qəbul edilib.");
            }

            received.Add((line, quantity, serials));
        }

        if (received.Count == 0 && !dto.CloseWithShortage)
            throw new BadRequestException("Qəbul edilən miqdar yazılmayıb.");

        await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            foreach (var (line, quantity, serials) in received)
            {
                var balance = await _store.GetOrCreateBalanceAsync(companyId, transfer.ToWarehouseId, line.StoreProductId, ct);
                var before = balance.Quantity;
                balance.Quantity += quantity;
                line.ReceivedQuantity += quantity;

                await _store.AddMovementAsync(new StoreStockMovement
                {
                    CompanyId = companyId,
                    WarehouseId = transfer.ToWarehouseId,
                    StoreProductId = line.StoreProductId,
                    Type = StoreStockMovementType.TransferIn,
                    Quantity = quantity,
                    BalanceBefore = before,
                    BalanceAfter = balance.Quantity,
                    UnitCost = line.UnitCost,
                    DocumentType = "Transfer",
                    DocumentId = transfer.Id,
                    DocumentNo = transfer.DocumentNo,
                    Reason = $"← {transfer.FromWarehouse.Name}",
                    CreatedByUserId = userId,
                }, ct);

                if (line.StoreProduct.TracksSerial)
                {
                    line.ReceivedSerialNumbers = string.Join(",", Split(line.ReceivedSerialNumbers).Concat(serials));
                    foreach (var unit in await _store.FindSerialUnitsAsync(companyId, serials, ct))
                    {
                        unit.Status = StoreSerialStatus.InStock;
                        unit.WarehouseId = transfer.ToWarehouseId;
                        await _store.AddSerialEventAsync(new StoreSerialEvent
                        {
                            StoreSerialUnitId = unit.Id,
                            Type = StoreSerialEventType.TransferIn,
                            WarehouseId = transfer.ToWarehouseId,
                            DocumentType = "Transfer",
                            DocumentId = transfer.Id,
                            DocumentNo = transfer.DocumentNo,
                            CreatedByUserId = userId,
                        }, ct);
                    }
                }
            }

            var allIn = transfer.Lines.All(l => l.ReceivedQuantity >= l.ShippedQuantity);
            if (!allIn && dto.CloseWithShortage)
            {
                // What never arrived is noted as a shortage and the transfer is closed.
                foreach (var line in transfer.Lines.Where(l => l.ReceivedQuantity < l.ShippedQuantity))
                {
                    line.ShortageQuantity = line.ShippedQuantity - line.ReceivedQuantity;
                    if (line.StoreProduct.TracksSerial)
                    {
                        var missing = Split(line.SerialNumbers).Except(Split(line.ReceivedSerialNumbers)).ToList();
                        foreach (var unit in await _store.FindSerialUnitsAsync(companyId, missing, ct))
                        {
                            unit.Status = StoreSerialStatus.WrittenOff;
                            await _store.AddSerialEventAsync(new StoreSerialEvent
                            {
                                StoreSerialUnitId = unit.Id,
                                Type = StoreSerialEventType.WrittenOff,
                                DocumentType = "Transfer",
                                DocumentId = transfer.Id,
                                DocumentNo = transfer.DocumentNo,
                                Note = "Transfer çatışmazlığı",
                                CreatedByUserId = userId,
                            }, ct);
                        }
                    }
                }
            }

            if (allIn || dto.CloseWithShortage)
            {
                transfer.Status = StoreTransferStatus.Received;
                transfer.ReceivedAtUtc = DateTime.UtcNow;
                transfer.ReceivedByUserId = userId;
            }
            else
            {
                transfer.Status = StoreTransferStatus.PartiallyReceived;
            }

            await _ops.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            await _notifier.NotifyHoldersAsync(
                AppPermissions.StoreTransferShip, "Transfer qəbul edildi",
                $"{transfer.DocumentNo}: {transfer.ToWarehouse.Name} anbarı qəbul etdi" +
                (transfer.Lines.Any(l => l.ShortageQuantity > 0) ? " (çatışmazlıqla)." : transfer.Status == StoreTransferStatus.PartiallyReceived ? " (qismən)." : "."),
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
