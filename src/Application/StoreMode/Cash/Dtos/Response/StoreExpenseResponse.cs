namespace Application.StoreMode.Cash.Dtos.Response;

public class StoreExpenseResponse
{
    public int Id { get; set; }
    public string DocumentNo { get; set; } = default!;
    public DateTime DocumentDate { get; set; }
    public string? Note { get; set; }
    public string? AuthorName { get; set; }
    public decimal Total { get; set; }
    public bool IsCancelled { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public string? CancelReason { get; set; }
    public List<StoreExpenseLineResponse> Lines { get; set; } = new();
}
