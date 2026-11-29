namespace Application.Orders.Dtos.Response;

public class ReceiptListResponse
{
    /// <summary>The days the list covers (calendar days of the business day, both inclusive).</summary>
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }

    /// <summary>The exact range the list covers (clock time): the days, or the time range inside them when times were given. End exclusive.</summary>
    public DateTime FromDateTime { get; set; }
    public DateTime ToDateTime { get; set; }
    public int Count { get; set; }
    public decimal Total { get; set; }
    public List<ReceiptListItem> Items { get; set; } = new();
}
