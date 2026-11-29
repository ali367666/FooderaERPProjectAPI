using Domain.Enums;

namespace Application.StoreMode.Dtos.Request;

public class StoreCashMovementRequest
{
    public StoreCashMovementType Type { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = default!;

    /// <summary>A manager's credentials, when the cashier lacks the permission for this kind of cash movement.</summary>
    public StoreApprovalRequest? Approval { get; set; }
}
