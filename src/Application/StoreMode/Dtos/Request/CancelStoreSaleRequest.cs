namespace Application.StoreMode.Dtos.Request;

public class CancelStoreSaleRequest
{
    public string Reason { get; set; } = default!;
    public StoreApprovalRequest? Approval { get; set; }
}
