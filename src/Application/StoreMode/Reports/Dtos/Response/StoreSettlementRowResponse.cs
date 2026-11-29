namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreSettlementRowResponse
{
    public int PartyId { get; set; }
    public string Name { get; set; } = default!;
    public string? Phone { get; set; }
    public decimal OpeningDebt { get; set; }
    public decimal Increase { get; set; }
    public decimal Decrease { get; set; }
    public decimal ClosingDebt { get; set; }
    public List<StoreSettlementEntryResponse> Entries { get; set; } = new();
}
