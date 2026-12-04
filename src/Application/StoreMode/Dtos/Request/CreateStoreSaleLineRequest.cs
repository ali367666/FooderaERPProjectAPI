namespace Application.StoreMode.Dtos.Request;

public class CreateStoreSaleLineRequest
{
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }

    /// <summary>Discount on this line in AZN (needs the discount permission or a manager's approval).</summary>
    public decimal DiscountAmount { get; set; }

    /// <summary>Discount on this line in percent (0–100); when given, it is used instead of <see cref="DiscountAmount"/>.</summary>
    public decimal? DiscountPercent { get; set; }

    /// <summary>A price other than the list price (needs the price-change permission or approval, and a reason).</summary>
    public decimal? OverridePrice { get; set; }
    public string? PriceChangeReason { get; set; }

    /// <summary>For a serial / IMEI product: the units sold, as many as the quantity.</summary>
    public List<string>? SerialNumbers { get; set; }
}
