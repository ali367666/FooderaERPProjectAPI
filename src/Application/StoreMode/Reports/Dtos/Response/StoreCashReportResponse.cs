namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreCashReportResponse
{
    public decimal TotalIn { get; set; }
    public decimal TotalOut { get; set; }
    public List<StoreCashReportMovement> Movements { get; set; } = new();
    public List<StoreCashReportShift> Shifts { get; set; } = new();
    public decimal TotalDifference { get; set; }
}
