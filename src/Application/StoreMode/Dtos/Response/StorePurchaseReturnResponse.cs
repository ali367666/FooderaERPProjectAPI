namespace Application.StoreMode.Dtos.Response;

public class StorePurchaseReturnResponse
{
    public int Id { get; set; }
    public string DocumentNo { get; set; } = default!;
    public DateTime CreatedAtUtc { get; set; }
    public string Reason { get; set; } = default!;
    public decimal Total { get; set; }
    public List<StorePurchaseReturnLineResponse> Lines { get; set; } = new();
}
