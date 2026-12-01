namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreCashSummaryRow
{
    public int RegisterId { get; set; }
    public string RegisterName { get; set; } = default!;
    public decimal Opening { get; set; }
    public decimal Income { get; set; }
    public decimal Outcome { get; set; }
    public decimal Closing { get; set; }
}
