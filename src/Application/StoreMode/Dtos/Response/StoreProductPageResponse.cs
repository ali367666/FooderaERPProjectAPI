namespace Application.StoreMode.Dtos.Response;

public class StoreProductPageResponse
{
    public int Total { get; set; }
    public List<StoreProductResponse> Items { get; set; } = new();
}
