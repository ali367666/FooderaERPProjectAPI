using Domain.Common;
using Domain.Enums;

namespace Domain.Entities.StoreMode;

/// <summary>Cash put into or taken out of the till outside a sale; counted in the shift's reports.</summary>
public class StoreCashMovement : CompanyEntity<int>
{
    public int StoreCashShiftId { get; set; }
    public StoreCashShift StoreCashShift { get; set; } = default!;

    public StoreCashMovementType Type { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = default!;

    /// <summary>A manager who approved it, when approval was required.</summary>
    public int? ApprovedByUserId { get; set; }
}
