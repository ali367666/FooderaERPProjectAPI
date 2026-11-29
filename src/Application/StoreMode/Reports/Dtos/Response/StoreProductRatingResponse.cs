namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreProductRatingResponse
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public bool Least { get; set; }

    /// <summary>How many different products sold in the period (the list may show only the first part).</summary>
    public int ProductCount { get; set; }
    public decimal TotalQuantity { get; set; }
    public decimal TotalAmount { get; set; }
    public List<StoreProductRatingRow> Rows { get; set; } = new();
}
