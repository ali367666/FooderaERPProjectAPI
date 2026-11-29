namespace Application.Finance.Dtos;

public class FinanceReportRequest
{
    public FinanceGranularity Granularity { get; set; } = FinanceGranularity.Month;

    /// <summary>Any day inside the wanted week / month / year; defaults to the current business day.</summary>
    public DateTime? Date { get; set; }

    /// <summary>Limit to one branch; the whole company when empty.</summary>
    public int? RestaurantId { get; set; }
}
