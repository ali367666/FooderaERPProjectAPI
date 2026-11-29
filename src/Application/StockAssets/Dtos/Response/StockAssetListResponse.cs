namespace Application.StockAssets.Dtos.Response;

public class StockAssetListResponse
{
    public decimal TotalValueAzn { get; set; }
    public List<StockAssetResponse> Items { get; set; } = new();
}
