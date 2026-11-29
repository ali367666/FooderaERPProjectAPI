namespace Application.Order.Dtos.Response;

/// <summary>The cards above the list: they follow the period, branch and search, not the status filter.</summary>
public class SalesDocumentsSummary
{
    public decimal TotalSales { get; set; }
    public int ReceiptCount { get; set; }
    public int CancelledCount { get; set; }
    public decimal TotalDiscount { get; set; }
    /// <summary>Null without a start date or without earlier sales.</summary>
    public decimal? SalesChangePercent { get; set; }
}
