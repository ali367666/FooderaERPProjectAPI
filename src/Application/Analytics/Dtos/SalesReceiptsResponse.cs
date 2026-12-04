namespace Application.Analytics.Dtos;

/// <summary>One page of receipts that matched the filter, with the count and sum of all matches.</summary>
public class SalesReceiptsResponse
{
    public int Total { get; set; }
    public decimal TotalAmount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public List<SalesReportReceiptDto> Items { get; set; } = new();
}
