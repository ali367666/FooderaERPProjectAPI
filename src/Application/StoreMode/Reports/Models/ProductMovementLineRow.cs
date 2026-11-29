using Domain.Enums;

namespace Application.StoreMode.Reports.Models;

public record ProductMovementLineRow(
    DateTime CreatedAtUtc, int WarehouseId, string WarehouseName, StoreStockMovementType Type, decimal Quantity, decimal UnitCost,
    decimal BalanceAfter, string? DocumentType, string? DocumentNo, string? Reason);
