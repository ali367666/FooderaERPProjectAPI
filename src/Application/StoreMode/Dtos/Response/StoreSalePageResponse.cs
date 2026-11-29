namespace Application.StoreMode.Dtos.Response;

public class StoreSalePageResponse
{
    public int Total { get; set; }
    public List<StoreSaleListItemResponse> Items { get; set; } = new();
}
