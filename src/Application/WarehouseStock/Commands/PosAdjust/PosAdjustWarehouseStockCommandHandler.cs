using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Common.Responce;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using MediatR;

namespace Application.WarehouseStock.Commands.PosAdjust;

/// <summary>
/// A correction typed on the POS ("there are really 4 left"): sets the balance and writes the difference as a stock movement, so the
/// movement history and reports agree with the balance. A correction that changes nothing writes nothing.
/// </summary>
public class PosAdjustWarehouseStockCommandHandler : IRequestHandler<PosAdjustWarehouseStockCommand, BaseResponse>
{
    private readonly IWarehouseStockRepository _warehouseStockRepository;
    private readonly IStockMovementRepository _stockMovementRepository;
    private readonly IWarehouseRepository _warehouseRepository;
    private readonly IStockItemRepository _stockItemRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IAuditLogService _auditLogService;

    public PosAdjustWarehouseStockCommandHandler(
        IWarehouseStockRepository warehouseStockRepository,
        IStockMovementRepository stockMovementRepository,
        IWarehouseRepository warehouseRepository,
        IStockItemRepository stockItemRepository,
        ICurrentUserService currentUserService,
        IAuditLogService auditLogService)
    {
        _warehouseStockRepository = warehouseStockRepository;
        _stockMovementRepository = stockMovementRepository;
        _warehouseRepository = warehouseRepository;
        _stockItemRepository = stockItemRepository;
        _currentUserService = currentUserService;
        _auditLogService = auditLogService;
    }

    public async Task<BaseResponse> Handle(PosAdjustWarehouseStockCommand request, CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.CompanyId;
        var dto = request.Request;

        if (dto.NewQuantity < 0)
            return BaseResponse.Fail("Miqdar mənfi ola bilməz.");

        // A balance is only ever created or changed for a warehouse and a stock item of the user's own company.
        var warehouse = await _warehouseRepository.GetByIdAsync(dto.WarehouseId, cancellationToken);
        if (warehouse is null || warehouse.CompanyId != companyId)
            return BaseResponse.Fail("Anbar tapılmadı.");
        var item = await _stockItemRepository.GetByIdAsync(dto.StockItemId, cancellationToken);
        if (item is null || item.CompanyId != companyId)
            return BaseResponse.Fail("Stok məhsulu tapılmadı.");

        var row = await _warehouseStockRepository.GetByWarehouseAndStockItemAsync(
            companyId, dto.WarehouseId, dto.StockItemId, cancellationToken);

        var oldQuantity = row?.Quantity ?? 0;

        if (row is null)
        {
            row = await _warehouseStockRepository.GetOrCreateZeroBalanceAsync(
                companyId, dto.WarehouseId, dto.StockItemId, dto.UnitId, _currentUserService.UserId, DateTime.UtcNow, cancellationToken);
        }

        var difference = dto.NewQuantity - oldQuantity;
        var now = DateTime.UtcNow;

        row.Quantity = dto.NewQuantity;
        row.LastModifiedAtUtc = now;
        row.LastModifiedByUserId = _currentUserService.UserId;

        if (difference != 0)
        {
            var increase = difference > 0;
            await _stockMovementRepository.AddAsync(
                new StockMovement
                {
                    CompanyId = companyId,
                    WarehouseId = dto.WarehouseId,
                    FromWarehouseId = increase ? null : dto.WarehouseId,
                    ToWarehouseId = increase ? dto.WarehouseId : null,
                    StockItemId = dto.StockItemId,
                    Type = increase ? StockMovementType.ManualIn : StockMovementType.AdjustmentOut,
                    SourceType = StockMovementSourceType.StockAdjustment,
                    MovementDate = now,
                    Quantity = Math.Abs(difference),
                    Note = $"POS düzəlişi: {oldQuantity} → {dto.NewQuantity}",
                    CreatedByUserId = _currentUserService.UserId,
                    CreatedAtUtc = now,
                },
                cancellationToken);
        }

        // The balance and the movement share one unit of work, so they are saved together or not at all.
        await _warehouseStockRepository.SaveChangesAsync(cancellationToken);

        try
        {
            await _auditLogService.LogAsync(
                new AuditLogEntry
                {
                    EntityName = "WarehouseStock",
                    EntityId = row.Id.ToString(),
                    ActionType = "PosAdjust",
                    Message = $"POS-dan anbar düzəlişi: WarehouseId {dto.WarehouseId}, StockItemId {dto.StockItemId}, {oldQuantity} -> {dto.NewQuantity}",
                    IsSuccess = true
                },
                cancellationToken);
        }
        catch
        {
            // audit log failures must not block the operation
        }

        return BaseResponse.Ok("Anbar miqdarı yeniləndi.");
    }
}
