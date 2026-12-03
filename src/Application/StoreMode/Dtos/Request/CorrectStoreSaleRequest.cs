namespace Application.StoreMode.Dtos.Request;

public class CorrectStoreSaleRequest
{
    public string Reason { get; set; } = default!;

    /// <summary>Every line that stays or changes; a line left out is removed.</summary>
    public List<CorrectStoreSaleLineRequest> Lines { get; set; } = new();

    /// <summary>The payments the sale ends up with (cash and card only). Cash is the amount handed over, change included.</summary>
    public List<CreateStoreSalePaymentRequest> Payments { get; set; } = new();
}
