namespace Application.StoreMode.Dtos.Response;

public class StorePaymentAllocationResponse
{
    public int PurchaseId { get; set; }
    public string PurchaseDocumentNo { get; set; } = default!;
    public decimal Amount { get; set; }
}
