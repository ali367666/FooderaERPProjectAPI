namespace Application.StoreMode.Dtos.Response;

/// <summary>A supplier's account for a period: opening balance, every movement, closing balance.</summary>
public class StoreSupplierStatementResponse
{
    public StoreSupplierResponse Supplier { get; set; } = default!;
    public decimal OpeningBalance { get; set; }
    public decimal TotalIncrease { get; set; }
    public decimal TotalDecrease { get; set; }
    public decimal ClosingBalance { get; set; }
    public List<StoreLedgerEntryResponse> Entries { get; set; } = new();
    public List<StoreSupplierPaymentResponse> Payments { get; set; } = new();
}
