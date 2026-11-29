using Application.StoreMode.Dtos.Request;

namespace Application.StoreMode.Approvals.Dtos.Request;

public class CheckStoreApprovalRequest
{
    /// <summary>What the cashier is about to do at the till: "RemoveLine" (take a product out of the cart) or "ClearCart".</summary>
    public string Action { get; set; } = default!;

    /// <summary>A short description for the log (e.g. the product name).</summary>
    public string? Detail { get; set; }

    public StoreApprovalRequest? Approval { get; set; }
}
