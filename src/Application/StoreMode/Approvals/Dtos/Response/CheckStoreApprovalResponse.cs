namespace Application.StoreMode.Approvals.Dtos.Response;

public class CheckStoreApprovalResponse
{
    public bool Approved { get; set; }

    /// <summary>True when a manager approved it (false when the cashier may do it on their own).</summary>
    public bool ByManager { get; set; }
}
