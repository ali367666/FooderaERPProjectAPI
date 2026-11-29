namespace Application.StockPurchase.Dtos.Response;

public class StockPurchasePaymentResponse
{
    public int Id { get; set; }
    public decimal Amount { get; set; }
    public string? Note { get; set; }
    public DateTime PaidAtUtc { get; set; }
    public int? PaidByUserId { get; set; }
    public string? PaidByUserName { get; set; }

    /// <summary>What was still owed right after this payment (AZN).</summary>
    public decimal RemainingAfterAzn { get; set; }
}
