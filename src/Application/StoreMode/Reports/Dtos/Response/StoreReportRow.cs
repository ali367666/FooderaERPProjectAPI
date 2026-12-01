namespace Application.StoreMode.Reports.Dtos.Response;

// ---- DTOs ----------------------------------------------------------------------------------

public class StoreReportRow
{
    public string Key { get; set; } = default!;
    public string Name { get; set; } = default!;
    public int Count { get; set; }
    public decimal Quantity { get; set; }
    public decimal Amount { get; set; }
    public decimal Cost { get; set; }
    public decimal Profit { get; set; }
}
