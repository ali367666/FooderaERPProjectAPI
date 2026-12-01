namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreSettlementsResponse
{
    /// <summary>"customers" or "suppliers".</summary>
    public string PartyType { get; set; } = default!;
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public decimal OpeningDebt { get; set; }
    public decimal Increase { get; set; }
    public decimal Decrease { get; set; }
    public decimal ClosingDebt { get; set; }
    public List<StoreSettlementRowResponse> Rows { get; set; } = new();
}
