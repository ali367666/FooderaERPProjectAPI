namespace Application.Analytics.Dtos;

public class SalesReportPaymentShareDto
{
    /// <summary>Cash, Card or Credit.</summary>
    public string Method { get; set; } = default!;
    public decimal Amount { get; set; }
    public decimal Percent { get; set; }
}
