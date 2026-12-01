namespace Application.StoreMode.Cash.Dtos.Response;

public class StoreShiftDocumentProductResponse
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = default!;
    public string? Barcode { get; set; }
    public decimal SoldQuantity { get; set; }
    public decimal SoldAmount { get; set; }
    public decimal ReturnedQuantity { get; set; }
    public decimal ReturnedAmount { get; set; }
}
