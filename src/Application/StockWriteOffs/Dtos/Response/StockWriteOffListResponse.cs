namespace Application.StockWriteOffs.Dtos.Response;

public class StockWriteOffListResponse
{
    /// <summary>How many write-offs of the list each reason has.</summary>
    public List<StockWriteOffReasonTotal> ByReason { get; set; } = new();
    public decimal TotalLossAzn { get; set; }
    public List<StockWriteOffResponse> Items { get; set; } = new();
}
