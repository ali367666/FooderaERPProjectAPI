using Domain.Common;

namespace Domain.Entities.StoreMode;

/// <summary>A manager's approval of a sensitive step (big discount, price change, cancel, return): who approved, why, when.</summary>
public class StoreApprovalLog : CompanyEntity<int>
{
    public string Action { get; set; } = default!;
    public string? DocumentType { get; set; }
    public int? DocumentId { get; set; }
    public string? DocumentNo { get; set; }

    /// <summary>The manager who approved. The cashier who asked is <c>CreatedByUserId</c>.</summary>
    public int ApprovedByUserId { get; set; }
    public string? Reason { get; set; }
}
