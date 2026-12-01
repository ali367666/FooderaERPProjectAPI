namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreBonusReportResponse
{
    public decimal TotalEarned { get; set; }
    public decimal TotalSpent { get; set; }
    public decimal TotalReversed { get; set; }
    public List<StoreBonusReportRow> Customers { get; set; } = new();
}
