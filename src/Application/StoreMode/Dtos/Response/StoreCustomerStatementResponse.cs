namespace Application.StoreMode.Dtos.Response;

/// <summary>A customer's account: debt movements, bonus movements and the payments taken.</summary>
public class StoreCustomerStatementResponse
{
    public StoreCustomerResponse Customer { get; set; } = default!;
    public List<StoreLedgerEntryResponse> DebtEntries { get; set; } = new();
    public List<StoreBonusEntryResponse> BonusEntries { get; set; } = new();
    public List<StoreCustomerPaymentResponse> Payments { get; set; } = new();
}
