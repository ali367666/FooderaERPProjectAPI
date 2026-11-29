namespace Application.StoreMode.Dtos.Response;

public class StoreSaleLineResponse
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = default!;
    public string? Barcode { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal ListPrice { get; set; }
    public string? PriceChangeReason { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal VatPercent { get; set; }
    public decimal VatAmount { get; set; }
    public decimal LineTotal { get; set; }
    public int LineId { get; set; }
    public List<string> SerialNumbers { get; set; } = new();
}
