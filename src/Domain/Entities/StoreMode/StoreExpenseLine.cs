using Domain.Common;

namespace Domain.Entities.StoreMode;

public class StoreExpenseLine : BaseEntity<int>
{
    public int StoreExpenseId { get; set; }
    public StoreExpense StoreExpense { get; set; } = default!;

    public int StoreCashRegisterId { get; set; }
    public StoreCashRegister StoreCashRegister { get; set; } = default!;

    /// <summary>The shift of that till the money was taken out of.</summary>
    public int StoreCashShiftId { get; set; }

    public int StoreExpenseItemId { get; set; }
    public StoreExpenseItem StoreExpenseItem { get; set; } = default!;

    /// <summary>To whom the money was paid (kimə).</summary>
    public string? Payee { get; set; }

    public decimal Amount { get; set; }
    public string? Note { get; set; }

    /// <summary>The cash movement (out) this line made, and the one that took it back when the document was cancelled.</summary>
    public int? StoreCashMovementId { get; set; }
    public int? ReversalMovementId { get; set; }
}
