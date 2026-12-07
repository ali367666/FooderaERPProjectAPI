namespace Application.StoreMode.Dtos.Request;

public class HeldCartLine
{
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal DiscountAmount { get; set; }
    /// <summary>The changed unit price; null while the list price applies.</summary>
    public decimal? OverridePrice { get; set; }
    public string? PriceChangeReason { get; set; }
    public List<string>? SerialNumbers { get; set; }
}
