namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreBonusReportRow
{
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = default!;
    public decimal Earned { get; set; }
    public decimal Spent { get; set; }
    public decimal Reversed { get; set; }
    public decimal Refunded { get; set; }
    public decimal Adjusted { get; set; }
    public decimal Expired { get; set; }
    public decimal Net { get; set; }

    /// <summary>Balance at the start of the period.</summary>
    public decimal Opening { get; set; }

    /// <summary>Everything that added bonus in the period (earned, refunded, positive adjustments).</summary>
    public decimal Increase { get; set; }

    /// <summary>Everything that took bonus away in the period (paid with, reversed, expired, negative adjustments).</summary>
    public decimal Decrease { get; set; }

    /// <summary>Balance at the end of the period.</summary>
    public decimal Closing { get; set; }

    /// <summary>Balance right now.</summary>
    public decimal Current { get; set; }
}
