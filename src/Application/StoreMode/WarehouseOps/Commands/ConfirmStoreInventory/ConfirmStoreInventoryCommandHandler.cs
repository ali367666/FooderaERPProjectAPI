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

namespace Application.StoreMode.WarehouseOps.Commands.ConfirmStoreInventory;

public class ConfirmStoreInventoryCommandHandler : StoreInventoryHandlerBase, IRequestHandler<ConfirmStoreInventoryCommand, StoreInventoryResponse>
{
    private readonly IStoreWarehouseOpsRepository _ops;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly StoreNotifier _notifier;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public ConfirmStoreInventoryCommandHandler(
        IStoreWarehouseOpsRepository ops, IStoreRepository store, ICurrentUserService currentUser, IUnitOfWork unitOfWork, StoreNotifier notifier, Application.StoreMode.Access.StoreAccessService access)
        : base(store)
    {
        _ops = ops;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _notifier = notifier;
        _access = access;
    }

    /// <summary>Confirming turns the differences into stock adjustments (counted minus what was expected, applied to the current stock).</summary>
    public async Task<StoreInventoryResponse> Handle(ConfirmStoreInventoryCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var userId = _currentUser.UserId;

        var inv = await _ops.GetInventoryAsync(command.Id, companyId, ct) ?? throw new NotFoundException("İnventarizasiya tapılmadı.");
        await _access.EnsureWarehouseAsync(inv.WarehouseId, ct);
        if (inv.Status != StoreInventoryStatus.Draft)
            throw new BadRequestException("Bu inventarizasiya artıq bağlanıb.");
        if (inv.Lines.All(l => l.CountedQuantity is null))
            throw new BadRequestException("Heç bir məhsul sayılmayıb.");

        var missingReason = inv.Lines.FirstOrDefault(l => l.CountedQuantity is { } c && c != l.ExpectedQuantity && string.IsNullOrWhiteSpace(l.Reason));
        if (missingReason is not null)
            throw new BadRequestException($"\"{missingReason.StoreProduct.Name}\" üçün fərqin səbəbi yazılmalıdır.");

        await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            foreach (var line in inv.Lines.Where(l => l.CountedQuantity is not null))
            {
                line.Difference = line.CountedQuantity!.Value - line.ExpectedQuantity;
                line.UnitCost = line.StoreProduct.AverageCost > 0 ? line.StoreProduct.AverageCost : line.UnitCost;
                if (line.Difference == 0)
                    continue;

                var balance = await _store.GetOrCreateBalanceAsync(companyId, inv.WarehouseId, line.StoreProductId, ct);
                var before = balance.Quantity;
                balance.Quantity += line.Difference;

                await _store.AddMovementAsync(new StoreStockMovement
                {
                    CompanyId = companyId,
                    WarehouseId = inv.WarehouseId,
                    StoreProductId = line.StoreProductId,
                    Type = line.Difference > 0 ? StoreStockMovementType.AdjustmentIncrease : StoreStockMovementType.AdjustmentDecrease,
                    Quantity = line.Difference,
                    BalanceBefore = before,
                    BalanceAfter = balance.Quantity,
                    UnitCost = line.UnitCost,
                    DocumentType = "Inventory",
                    DocumentId = inv.Id,
                    DocumentNo = inv.DocumentNo,
                    Reason = line.Reason,
                    CreatedByUserId = userId,
                }, ct);
            }

            inv.Status = StoreInventoryStatus.Confirmed;
            inv.ConfirmedAtUtc = DateTime.UtcNow;
            inv.ConfirmedByUserId = userId;
            await _ops.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            var differing = inv.Lines.Count(l => l.Difference != 0);
            if (differing > 0)
                await _notifier.NotifyHoldersAsync(
                    AppPermissions.StoreReportView, "İnventarizasiya fərqi",
                    $"{inv.DocumentNo} ({inv.Warehouse.Name}): {differing} məhsulda fərq tapıldı.",
                    "StoreInventory", inv.Id, "StoreInventory", ct);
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

        return await MapAsync(inv, includeLines: true, ct);
    }
}
