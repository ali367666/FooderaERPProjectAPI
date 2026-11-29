using Domain.Common;
using Domain.Enums;

namespace Domain.Entities.StoreMode;

/// <summary>Money a customer paid towards what they owe, taken at the till (cash lands in the shift's cash).</summary>
public class StoreCustomerPayment : CompanyEntity<int>
{
    public string DocumentNo { get; set; } = default!;

    public int StoreCustomerId { get; set; }
    public StoreCustomer StoreCustomer { get; set; } = default!;

    public decimal Amount { get; set; }
    public StorePaymentMethod Method { get; set; } = StorePaymentMethod.Cash;

    /// <summary>The shift of the till it was taken at.</summary>
    public int StoreCashShiftId { get; set; }
    public StoreCashShift StoreCashShift { get; set; } = default!;

    public string? Reference { get; set; }
    public string? Note { get; set; }
    /// <summary>Set when the payment was cancelled (by a counter ledger entry); the payment itself is never deleted.</summary>
    public DateTime? ReversedAtUtc { get; set; }
    public int? ReversedByUserId { get; set; }
    public string? ReverseReason { get; set; }
}
