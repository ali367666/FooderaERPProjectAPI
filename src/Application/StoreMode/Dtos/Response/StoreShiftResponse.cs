using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

public class StoreShiftResponse
{
    public int Id { get; set; }

    /// <summary>The shift document's code (NV-000123).</summary>
    public string Code => $"NV-{Id:D6}";
    public int StoreCashRegisterId { get; set; }
    public string RegisterName { get; set; } = default!;
    public int RestaurantId { get; set; }
    public int CashierUserId { get; set; }
    public string? CashierName { get; set; }
    public StoreShiftStatus Status { get; set; }
    public DateTime OpenedAtUtc { get; set; }
    public decimal OpeningCash { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public decimal? ExpectedCash { get; set; }
    public decimal? ActualCash { get; set; }
    public decimal? CashDifference { get; set; }
}
