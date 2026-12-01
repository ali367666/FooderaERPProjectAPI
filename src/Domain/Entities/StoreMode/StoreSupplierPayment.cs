using Domain.Common;
using Domain.Enums;

namespace Domain.Entities.StoreMode;

/// <summary>
/// Money paid to a supplier. It is spread over one or more purchases (<see cref="Allocations"/>); what is left
/// over stays as an advance on the supplier's account.
/// </summary>
public class StoreSupplierPayment : CompanyEntity<int>
{
    public string DocumentNo { get; set; } = default!;

    public int StoreSupplierId { get; set; }
    public StoreSupplier StoreSupplier { get; set; } = default!;

    public decimal Amount { get; set; }
    public StorePaymentMethod Method { get; set; } = StorePaymentMethod.Cash;
    public DateTime PaymentDate { get; set; } = DateTime.UtcNow;

    /// <summary>The bank reference or receipt number.</summary>
    public string? Reference { get; set; }
    public string? Note { get; set; }

    public ICollection<StorePaymentAllocation> Allocations { get; set; } = new List<StorePaymentAllocation>();

    /// <summary>Set when the payment was cancelled (by a counter ledger entry); the payment itself is never deleted.</summary>
    public DateTime? ReversedAtUtc { get; set; }
    public int? ReversedByUserId { get; set; }
    public string? ReverseReason { get; set; }
}
