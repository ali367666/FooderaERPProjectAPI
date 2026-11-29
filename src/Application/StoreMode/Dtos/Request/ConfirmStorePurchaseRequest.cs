namespace Application.StoreMode.Dtos.Request;

public class ConfirmStorePurchaseRequest
{
    /// <summary>Optional: money paid to the supplier at once for this purchase.</summary>
    public ConfirmPurchasePayment? Payment { get; set; }
}
