using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.StoreMode.Stock.Commands.AdjustStoreStock;

public class AdjustStoreStockCommandHandler : StoreStockHandlerBase, IRequestHandler<AdjustStoreStockCommand, StoreStockBalanceResponse>
{
    private readonly IStoreRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private static readonly StoreStockMovementType[] AdjustTypes =
    {
        StoreStockMovementType.AdjustmentIncrease,
        StoreStockMovementType.AdjustmentDecrease,
        StoreStockMovementType.Waste,
        StoreStockMovementType.InternalUse,
    };

    public AdjustStoreStockCommandHandler(IStoreRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public async Task<StoreStockBalanceResponse> Handle(AdjustStoreStockCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var dto = command.Request;

        if (!AdjustTypes.Contains(dto.Type))
            throw new BadRequestException("Düzəliş növü yanlışdır.");
        if (dto.Quantity <= 0)
            throw new BadRequestException("Miqdar 0-dan böyük olmalıdır.");
        if (string.IsNullOrWhiteSpace(dto.Reason))
            throw new BadRequestException("Səbəb yazılmalıdır.");
        if (dto.UnitCost < 0)
            throw new BadRequestException("Maya dəyəri mənfi ola bilməz.");
        if (!await _repository.WarehouseExistsAsync(companyId, dto.WarehouseId, ct))
            throw new BadRequestException("Anbar tapılmadı.");

        var product = await _repository.GetProductAsync(dto.ProductId, companyId, ct)
            ?? throw new BadRequestException("Məhsul tapılmadı.");
        if (product.Unit == UnitOfMeasure.Piece && dto.Quantity != Math.Floor(dto.Quantity))
            throw new BadRequestException("Ədədlə satılan məhsulun miqdarı tam olmalıdır.");

        var increase = dto.Type == StoreStockMovementType.AdjustmentIncrease;
        var balance = await _repository.GetOrCreateBalanceAsync(companyId, dto.WarehouseId, dto.ProductId, ct);

        if (!increase)
        {
            var settings = await _repository.GetOrCreateSettingsAsync(companyId, ct);
            if (!settings.AllowNegativeStock && balance.Quantity < dto.Quantity)
                throw new BadRequestException(
                    $"\"{product.Name}\" anbarda kifayət qədər yoxdur (lazımdır: {dto.Quantity}, var: {balance.Quantity}).");
        }

        // Serial / IMEI tracked products move unit by unit.
        var serials = (dto.SerialNumbers ?? new()).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        if (product.TracksSerial)
        {
            if (dto.Quantity != Math.Floor(dto.Quantity) || serials.Count != (int)dto.Quantity)
                throw new BadRequestException($"\"{product.Name}\" üçün {dto.Quantity:0.##} ədəd IMEI/serial nömrəsi yazılmalıdır (yazılıb: {serials.Count}).");
            if (serials.Distinct().Count() != serials.Count)
                throw new BadRequestException("Eyni IMEI/serial nömrəsi iki dəfə yazılıb.");
        }
        else if (serials.Count > 0)
        {
            throw new BadRequestException($"\"{product.Name}\" IMEI/serial ilə izlənmir.");
        }

        // Added goods with a known cost move the weighted average cost.
        if (increase && dto.UnitCost is { } cost)
        {
            var onHand = Math.Max(0, await _repository.GetTotalQuantityAsync(companyId, product.Id, ct));
            product.AverageCost = Math.Round(
                (onHand * product.AverageCost + dto.Quantity * cost) / (onHand + dto.Quantity), 4, MidpointRounding.AwayFromZero);
        }

        var before = balance.Quantity;
        balance.Quantity += increase ? dto.Quantity : -dto.Quantity;

        if (product.TracksSerial)
        {
            var existing = await _repository.FindSerialUnitsAsync(companyId, serials, ct);
            if (increase)
            {
                if (existing.Count > 0)
                    throw new BadRequestException($"\"{existing[0].SerialNumber}\" nömrəsi artıq sistemdə var (IMEI/serial təkrar ola bilməz).");
                foreach (var serial in serials)
                {
                    var unit = new StoreSerialUnit
                    {
                        CompanyId = companyId,
                        StoreProductId = product.Id,
                        SerialNumber = serial,
                        WarehouseId = dto.WarehouseId,
                        Status = StoreSerialStatus.InStock,
                        CreatedByUserId = _currentUser.UserId,
                    };
                    unit.Events.Add(new StoreSerialEvent
                    {
                        Type = StoreSerialEventType.Received,
                        WarehouseId = dto.WarehouseId,
                        DocumentType = "Adjustment",
                        Note = dto.Reason.Trim(),
                        CreatedByUserId = _currentUser.UserId,
                    });
                    await _repository.AddSerialUnitAsync(unit, ct);
                }
            }
            else
            {
                foreach (var serial in serials)
                {
                    var unit = existing.FirstOrDefault(u => u.SerialNumber == serial);
                    if (unit is null || unit.StoreProductId != product.Id)
                        throw new BadRequestException($"\"{serial}\" nömrəsi bu məhsul üçün tapılmadı.");
                    if (unit.Status != StoreSerialStatus.InStock || unit.WarehouseId != dto.WarehouseId)
                        throw new BadRequestException($"\"{serial}\" bu anbarda stokda deyil.");

                    unit.Status = StoreSerialStatus.WrittenOff;
                    unit.WarehouseId = null;
                    await _repository.AddSerialEventAsync(new StoreSerialEvent
                    {
                        StoreSerialUnitId = unit.Id,
                        Type = StoreSerialEventType.WrittenOff,
                        WarehouseId = dto.WarehouseId,
                        DocumentType = "Adjustment",
                        Note = $"{dto.Type}: {dto.Reason.Trim()}",
                        CreatedByUserId = _currentUser.UserId,
                    }, ct);
                }
            }
        }

        await _repository.AddMovementAsync(new StoreStockMovement
        {
            CompanyId = companyId,
            WarehouseId = dto.WarehouseId,
            StoreProductId = product.Id,
            Type = dto.Type,
            Quantity = increase ? dto.Quantity : -dto.Quantity,
            BalanceBefore = before,
            BalanceAfter = balance.Quantity,
            UnitCost = product.AverageCost,
            DocumentType = "Adjustment",
            Reason = dto.Reason.Trim(),
            CreatedByUserId = _currentUser.UserId,
        }, ct);

        try
        {
            await _repository.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BadRequestException("Stok başqa əməliyyatla dəyişdi. Yenidən cəhd edin.");
        }

        var rows = await _repository.SearchBalancesAsync(companyId, dto.WarehouseId, product.Name, false, ct);
        return Map(rows.First(r => r.StoreProductId == product.Id));
    }
}
