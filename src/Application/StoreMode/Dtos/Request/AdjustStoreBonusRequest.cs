namespace Application.StoreMode.Dtos.Request;

public class AdjustStoreBonusRequest
{
    public int CustomerId { get; set; }

    /// <summary>Plus adds bonus, minus takes it away.</summary>
    public decimal Amount { get; set; }
    public string Reason { get; set; } = default!;
}
