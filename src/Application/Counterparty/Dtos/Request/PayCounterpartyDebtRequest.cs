namespace Application.Counterparty.Dtos.Request;

public class PayCounterpartyDebtRequest
{
    /// <summary>The branch whose till takes the money.</summary>
    public int RestaurantId { get; set; }
    public decimal Amount { get; set; }
}
