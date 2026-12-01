namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreStockSummaryWarehouse
{
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = default!;
    public StoreStockSummaryRowResponse Total { get; set; } = new();
    public List<StoreStockSummaryRowResponse> Rows { get; set; } = new();
}
