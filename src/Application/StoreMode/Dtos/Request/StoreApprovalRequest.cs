namespace Application.StoreMode.Dtos.Request;

/// <summary>
/// A manager's credentials for an approval at the till. Needed when the cashier lacks the permission for
/// the step (a big discount, a price change, a cancel, a return); the manager is recorded in the approval log.
/// </summary>
public class StoreApprovalRequest
{
    /// <summary>The manager's own staff code (the one they sign in to the POS with).</summary>
    public string? Code { get; set; }

    // Older clients: the manager's username and password.
    public string? UserName { get; set; }
    public string? Password { get; set; }
    public string? Reason { get; set; }
}
