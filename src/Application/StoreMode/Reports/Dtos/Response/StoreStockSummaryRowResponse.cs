namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreStockSummaryRowResponse
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = default!;
    public string? Barcode { get; set; }
    public decimal PurchasePrice { get; set; }
    public decimal SalePrice { get; set; }
    public decimal OpeningQty { get; set; }
    public decimal OpeningValue { get; set; }
    public decimal InQty { get; set; }
    public decimal InValue { get; set; }
    public decimal OutQty { get; set; }
    public decimal OutValue { get; set; }
    public decimal ClosingQty { get; set; }
    public decimal ClosingValue { get; set; }

    /// <summary>Closing quantity at the sale price.</summary>
    public decimal SaleAmount { get; set; }
}
