namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreSettlementEntryResponse
{
    public DateTime EntryDate { get; set; }
    public string TypeName { get; set; } = default!;
    public string? DocumentType { get; set; }
    public string? DocumentNo { get; set; }
    public string? Note { get; set; }

    /// <summary>What the debt grew by (0 when this movement shrank it).</summary>
    public decimal Increase { get; set; }

    /// <summary>What the debt shrank by (0 when this movement grew it).</summary>
    public decimal Decrease { get; set; }
}
