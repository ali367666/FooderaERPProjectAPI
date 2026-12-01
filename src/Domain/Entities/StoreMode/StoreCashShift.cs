using Domain.Common;
using Domain.Enums;

namespace Domain.Entities.StoreMode;

/// <summary>A cashier's working period on one till: opened with a starting cash amount, closed with a count.</summary>
public class StoreCashShift : CompanyEntity<int>
{
    public int StoreCashRegisterId { get; set; }
    public StoreCashRegister StoreCashRegister { get; set; } = default!;

    public int RestaurantId { get; set; }
    public int CashierUserId { get; set; }

    public StoreShiftStatus Status { get; set; } = StoreShiftStatus.Open;

    public DateTime OpenedAtUtc { get; set; } = DateTime.UtcNow;
    public decimal OpeningCash { get; set; }

    public DateTime? ClosedAtUtc { get; set; }
    public int? ClosedByUserId { get; set; }

    /// <summary>What the till should hold when the shift was closed.</summary>
    public decimal? ExpectedCash { get; set; }

    /// <summary>What was counted in the till at closing.</summary>
    public decimal? ActualCash { get; set; }
    public decimal? CashDifference { get; set; }
    public string? CloseNote { get; set; }
}
