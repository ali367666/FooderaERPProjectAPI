using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

// ---- Stock ---------------------------------------------------------------------------------

public class StoreStockBalanceResponse
{
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = default!;
    public int ProductId { get; set; }
    public string ProductName { get; set; } = default!;
    public string? Sku { get; set; }
    public string? PrimaryBarcode { get; set; }
    public UnitOfMeasure Unit { get; set; }
    public decimal Quantity { get; set; }
    public decimal MinimumStock { get; set; }
    public bool IsLow { get; set; }
    public decimal AverageCost { get; set; }

    /// <summary>Quantity times average cost (AZN).</summary>
    public decimal Value { get; set; }
}
