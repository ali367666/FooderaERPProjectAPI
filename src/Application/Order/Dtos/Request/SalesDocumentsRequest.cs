namespace Application.Order.Dtos.Request;

public class SalesDocumentsRequest
{
    /// <summary>First day (inclusive); empty = from the beginning. A time inside it narrows the first day.</summary>
    public DateTime? From { get; set; }
    /// <summary>Last day (inclusive); empty = the first day alone, or up to now without From.</summary>
    public DateTime? To { get; set; }
    public TimeSpan? FromTime { get; set; }
    public TimeSpan? ToTime { get; set; }
    /// <summary>Paid or Cancelled; empty = both.</summary>
    public string? Status { get; set; }
    /// <summary>Receipt number, order number or table name.</summary>
    public string? Search { get; set; }
    public int? RestaurantId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
}
