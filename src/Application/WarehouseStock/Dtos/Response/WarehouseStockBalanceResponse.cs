namespace Application.WarehouseStock.Dtos.Response;

public class WarehouseStockBalanceResponse
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = default!;
    public int StockItemId { get; set; }
    public string StockItemName { get; set; } = default!;
    public decimal Quantity { get; set; }
    public int UnitId { get; set; }
    public string UnitName { get; set; } = string.Empty;
    /// <summary>Average cost of a unit, else the last purchase price; 0 when never bought.</summary>
    public decimal UnitCostAzn { get; set; }
    public decimal ValueAzn { get; set; }
    public decimal MinimumStock { get; set; }
    /// <summary>The item's stock in all warehouses together; the level is judged on it.</summary>
    public decimal TotalQuantity { get; set; }
    /// <summary>Enough, Low or Critical.</summary>
    public string Level { get; set; } = "Enough";
}
