namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreCustomerDebtRow
{
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = default!;
    public decimal Debt { get; set; }
    public decimal Age0To30 { get; set; }
    public decimal Age31To60 { get; set; }
    public decimal Age61To90 { get; set; }
    public decimal Age90Plus { get; set; }
    public DateTime? OldestOpenDate { get; set; }
}
