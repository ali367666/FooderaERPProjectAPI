namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreStockSummaryResponse
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public StoreStockSummaryRowResponse Total { get; set; } = new();
    public List<StoreStockSummaryWarehouse> Warehouses { get; set; } = new();
}
