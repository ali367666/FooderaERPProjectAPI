namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreCustomerDebtReportResponse
{
    public decimal TotalDebt { get; set; }
    public decimal TotalOver30 { get; set; }
    public List<StoreCustomerDebtRow> Customers { get; set; } = new();
}
