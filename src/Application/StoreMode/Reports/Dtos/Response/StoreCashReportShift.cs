namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreCashReportShift
{
    public int ShiftId { get; set; }
    public string RegisterName { get; set; } = default!;
    public string? CashierName { get; set; }
    public DateTime OpenedAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public decimal? ExpectedCash { get; set; }
    public decimal? ActualCash { get; set; }
    public decimal? CashDifference { get; set; }
}
