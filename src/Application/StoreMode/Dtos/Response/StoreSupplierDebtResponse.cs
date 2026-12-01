namespace Application.StoreMode.Dtos.Response;

/// <summary>Per supplier: what is owed and how overdue it is, from the unpaid confirmed purchases.</summary>
public class StoreSupplierDebtResponse
{
    public int SupplierId { get; set; }
    public string SupplierName { get; set; } = default!;
    public decimal Balance { get; set; }
    public decimal Advance { get; set; }
    public decimal NotDue { get; set; }
    public decimal Overdue1To30 { get; set; }
    public decimal Overdue31To60 { get; set; }
    public decimal Overdue61To90 { get; set; }
    public decimal Overdue90Plus { get; set; }
    public decimal TotalOverdue => Overdue1To30 + Overdue31To60 + Overdue61To90 + Overdue90Plus;
    public DateTime? LastPaymentDate { get; set; }
    public List<StoreOpenPurchaseResponse> OpenPurchases { get; set; } = new();
}
