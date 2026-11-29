namespace Application.StoreMode.Dtos.Request;

public class ReturnStorePurchaseLineRequest
{
    public int PurchaseLineId { get; set; }
    public decimal Quantity { get; set; }
    public List<string>? SerialNumbers { get; set; }
}
