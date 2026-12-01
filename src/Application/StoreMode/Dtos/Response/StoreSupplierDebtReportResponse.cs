namespace Application.StoreMode.Dtos.Response;

public class StoreSupplierDebtReportResponse
{
    public decimal TotalOwed { get; set; }
    public decimal TotalOverdue { get; set; }
    public decimal TotalAdvance { get; set; }
    public List<StoreSupplierDebtResponse> Suppliers { get; set; } = new();
}
