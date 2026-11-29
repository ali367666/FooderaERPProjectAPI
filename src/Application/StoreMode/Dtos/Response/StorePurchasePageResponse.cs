namespace Application.StoreMode.Dtos.Response;

public class StorePurchasePageResponse
{
    public int Total { get; set; }
    public List<StorePurchaseListItemResponse> Items { get; set; } = new();
}
