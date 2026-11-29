namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreProductRatingRow
{
    public int Rank { get; set; }
    public int ProductId { get; set; }
    public string? Sku { get; set; }
    public string? Barcode { get; set; }
    public string ProductName { get; set; } = default!;
    public decimal SalePrice { get; set; }
    public decimal Quantity { get; set; }
    public decimal Amount { get; set; }
}
