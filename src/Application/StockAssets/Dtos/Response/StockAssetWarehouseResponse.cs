namespace Application.StockAssets.Dtos.Response;

// ---- DTOs ----------------------------------------------------------------------------------

public class StockAssetWarehouseResponse
{
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = default!;
    public decimal Quantity { get; set; }
}
