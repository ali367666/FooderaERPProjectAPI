namespace Application.Finance.Dtos;

/// <summary>A column of the summary chart: a day for week/month reports, a month for the year report.</summary>
public class FinanceBucketDto
{
    public string Label { get; set; } = default!;
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public decimal Income { get; set; }
    public decimal Expense { get; set; }
    public decimal Profit { get; set; }
}
