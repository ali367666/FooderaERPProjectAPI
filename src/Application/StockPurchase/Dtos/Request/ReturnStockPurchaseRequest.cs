namespace Application.StockPurchase.Dtos.Request;

/// <summary>Hands some of a purchase's goods back to the supplier (e.g. 5 of the 10 colas delivered).</summary>
public class ReturnStockPurchaseRequest
{
    public List<ReturnStockPurchaseLineRequest> Lines { get; set; } = new();
    public string? Note { get; set; }
}
