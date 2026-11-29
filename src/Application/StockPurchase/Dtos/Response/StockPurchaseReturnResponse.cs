namespace Application.StockPurchase.Dtos.Response;

public class StockPurchaseReturnResponse
{
    public int Id { get; set; }
    public DateTime ReturnedAtUtc { get; set; }
    public int? ReturnedByUserId { get; set; }
    public string? ReturnedByUserName { get; set; }
    public string? Note { get; set; }
    public decimal TotalAzn { get; set; }
    public List<StockPurchaseReturnLineResponse> Lines { get; set; } = new();
}
