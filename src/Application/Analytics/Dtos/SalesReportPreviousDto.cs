namespace Application.Analytics.Dtos;

/// <summary>The totals of the earlier period the cards are compared with.</summary>
public class SalesReportPreviousDto
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public decimal TotalRevenue { get; set; }
    public decimal CashTotal { get; set; }
    public decimal CardTotal { get; set; }
    public decimal CreditTotal { get; set; }
    public int OrderCount { get; set; }
}
