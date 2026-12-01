using Domain.Enums;

namespace Application.StoreMode.Reports.Models;

public record ProductFlowRow(
    int WarehouseId, string WarehouseName, int ProductId, string ProductName, string? Barcode, int? CategoryId, string? CategoryName,
    StoreStockMovementType Type, decimal OpeningQty, decimal OpeningValue, decimal PeriodQty, decimal PeriodValue);
