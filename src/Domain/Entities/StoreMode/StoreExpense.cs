using Domain.Common;

namespace Domain.Entities.StoreMode;

/// <summary>
/// An expense document (digər xərclər): money paid out of one or more tills for expense items - each line says which till, to whom, for which
/// item and how much. Every line takes its amount out of its till's open shift (a cash movement), so the till's expected cash follows.
/// A document is never deleted, only cancelled.
/// </summary>
public class StoreExpense : CompanyEntity<int>
{
    public string DocumentNo { get; set; } = default!;
    public DateTime DocumentDate { get; set; } = DateTime.UtcNow;
    public string? Note { get; set; }

    public DateTime? CancelledAtUtc { get; set; }
    public int? CancelledByUserId { get; set; }
    public string? CancelReason { get; set; }

    public ICollection<StoreExpenseLine> Lines { get; set; } = new List<StoreExpenseLine>();
}
