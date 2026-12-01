namespace Application.Common.Models;

public record StoreCostLayerRow(
    int Id, int WarehouseId, string WarehouseName, int ProductId, string ProductName, DateTime ReceivedAtUtc,
    decimal OriginalQuantity, decimal RemainingQuantity, decimal UnitCost, string? DocumentType, string? DocumentNo, bool IsOpeningBalance);
