namespace Application.Analytics.Dtos;

/// <summary>One business day of the period, for the trend chart. Days without sales are listed with zeros.</summary>
public class SalesReportDayDto
{
    public DateTime Date { get; set; }
    public decimal Revenue { get; set; }
    public decimal CashTotal { get; set; }
    public decimal CardTotal { get; set; }
    public decimal CreditTotal { get; set; }
    public int OrderCount { get; set; }
}
