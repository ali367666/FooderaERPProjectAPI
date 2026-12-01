namespace Application.StoreMode.Dtos.Response;

public class StorePurchaseReturnLineResponse
{
    public string ProductName { get; set; } = default!;
    public decimal Quantity { get; set; }
    public decimal Amount { get; set; }
}
