namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreProductFlowResponse
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public StoreProductFlowRowResponse Total { get; set; } = new();
    public List<StoreProductFlowRowResponse> Rows { get; set; } = new();
}
