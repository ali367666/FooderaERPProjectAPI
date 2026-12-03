namespace Application.Analytics.Dtos;

/// <summary>One hour of the business clock, for the trend chart of a single day. Hours without sales are listed with zeros.</summary>
public class SalesReportHourDto
{
    /// <summary>0–23, local business time.</summary>
    public int Hour { get; set; }
    public decimal Revenue { get; set; }
    public decimal CashTotal { get; set; }
    public decimal CardTotal { get; set; }
    public decimal CreditTotal { get; set; }
    public int OrderCount { get; set; }
}
