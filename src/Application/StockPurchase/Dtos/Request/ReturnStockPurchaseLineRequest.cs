namespace Application.StockPurchase.Dtos.Request;

public class ReturnStockPurchaseLineRequest
{
    /// <summary>The purchase line (<c>lines[].id</c> of the purchase) the goods are returned from.</summary>
    public int StockPurchaseLineId { get; set; }

    /// <summary>How much to hand back; at most what is still returnable on that line.</summary>
    public decimal Quantity { get; set; }
}
