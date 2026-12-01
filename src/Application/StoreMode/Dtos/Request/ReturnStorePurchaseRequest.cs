namespace Application.StoreMode.Dtos.Request;

public class ReturnStorePurchaseRequest
{
    public string Reason { get; set; } = default!;
    public List<ReturnStorePurchaseLineRequest> Lines { get; set; } = new();
}
