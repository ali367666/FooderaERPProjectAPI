namespace Application.Finance.Dtos;

public class FinanceReportResponse
{
    public FinanceGranularity Granularity { get; set; }
    public DateTime FromDate { get; set; }
    /// <summary>Last day of the period (inclusive).</summary>
    public DateTime ToDate { get; set; }
    public int? RestaurantId { get; set; }

    public decimal TotalIncome { get; set; }
    public decimal TotalExpense { get; set; }
    /// <summary>Income minus expense: what is left at the end of the period.</summary>
    public decimal Profit { get; set; }

    public List<FinanceBucketDto> Buckets { get; set; } = new();
    /// <summary>Only the days that had at least one income or expense.</summary>
    public List<FinanceDayDto> Days { get; set; } = new();
    public List<FinanceNameTotalDto> IncomeByName { get; set; } = new();
    public List<FinanceNameTotalDto> ExpenseByName { get; set; } = new();
    /// <summary>Profit as a share of income; 0 without income.</summary>
    public decimal ProfitMarginPercent => TotalIncome == 0 ? 0 : Math.Round(Profit / TotalIncome * 100, 2);
}
