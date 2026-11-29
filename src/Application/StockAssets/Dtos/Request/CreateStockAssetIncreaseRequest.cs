namespace Application.StockAssets.Dtos.Request;

public class CreateStockAssetIncreaseRequest
{
    public int WarehouseId { get; set; }
    public int StockItemId { get; set; }
    public decimal Quantity { get; set; }
    public string? Note { get; set; }
}
