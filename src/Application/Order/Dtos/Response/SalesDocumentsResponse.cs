namespace Application.Order.Dtos.Response;

public class SalesDocumentsResponse
{
    public SalesDocumentsSummary Summary { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public List<SalesDocumentRow> Items { get; set; } = new();
}
