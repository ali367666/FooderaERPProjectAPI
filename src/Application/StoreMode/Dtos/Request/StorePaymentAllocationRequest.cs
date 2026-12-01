namespace Application.StoreMode.Dtos.Request;

public class StorePaymentAllocationRequest
{
    public int PurchaseId { get; set; }
    public decimal Amount { get; set; }
}
