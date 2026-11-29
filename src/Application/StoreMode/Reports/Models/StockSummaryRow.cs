namespace Application.StoreMode.Reports.Models;

public record StockSummaryRow(
    int WarehouseId, string WarehouseName, int ProductId, string ProductName, string? Barcode, decimal PurchasePrice, decimal SalePrice,
    decimal OpeningQty, decimal OpeningValue, decimal InQty, decimal InValue, decimal OutQty, decimal OutValue);
