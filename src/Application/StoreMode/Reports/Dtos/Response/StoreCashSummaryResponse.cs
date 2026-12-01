namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreCashSummaryResponse
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public StoreCashSummaryRow Total { get; set; } = new();
    public List<StoreCashSummaryRow> Registers { get; set; } = new();
}
