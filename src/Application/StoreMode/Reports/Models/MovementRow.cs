using Domain.Enums;

namespace Application.StoreMode.Reports.Models;

public record MovementRow(
    StoreStockMovementType Type, int WarehouseId, string WarehouseName, int ProductId, decimal Quantity, decimal UnitCost, DateTime CreatedAtUtc);
