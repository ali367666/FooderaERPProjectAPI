namespace Application.StockPurchase.Dtos.Response;

public class StockPurchaseReturnLineResponse
{
    public int StockItemId { get; set; }
    public string StockItemName { get; set; } = default!;
    public decimal Quantity { get; set; }
    public decimal UnitPriceAzn { get; set; }
    public decimal TotalAzn { get; set; }
}
