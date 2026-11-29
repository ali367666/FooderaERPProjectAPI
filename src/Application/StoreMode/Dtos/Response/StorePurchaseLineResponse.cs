namespace Application.StoreMode.Dtos.Response;

public class StorePurchaseLineResponse
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = default!;
    public bool TracksSerial { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal VatPercent { get; set; }
    public decimal LineTotal { get; set; }
    public decimal NetUnitCost { get; set; }
    public decimal ReturnedQuantity { get; set; }
    public decimal ReturnableQuantity { get; set; }
    public List<string> SerialNumbers { get; set; } = new();
}
