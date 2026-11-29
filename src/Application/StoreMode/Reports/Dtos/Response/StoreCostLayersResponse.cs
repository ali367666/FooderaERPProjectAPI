namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreCostLayersResponse
{
    /// <summary>0 = weighted average (no layers), 1 = FIFO, 2 = LIFO.</summary>
    public int Method { get; set; }
    public decimal TotalValue { get; set; }
    public decimal TotalQuantity { get; set; }
    public List<StoreCostLayerResponse> Layers { get; set; } = new();
}
