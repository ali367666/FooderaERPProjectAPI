using Domain.Enums;

namespace Application.StockAssets.Dtos.Response;

public class StockAssetResponse
{
    public int StockItemId { get; set; }
    public string Name { get; set; } = default!;
    public string? Barcode { get; set; }
    public int CategoryId { get; set; }
    public StockItemType Type { get; set; }
    public string CategoryName { get; set; } = default!;
    public UnitOfMeasure Unit { get; set; }
    public decimal TotalQuantity { get; set; }
    public decimal? AverageCostAzn { get; set; }

    /// <summary>Total quantity times the average cost (AZN); 0 when no cost is known.</summary>
    public decimal ValueAzn { get; set; }

    public List<StockAssetWarehouseResponse> Warehouses { get; set; } = new();
}
