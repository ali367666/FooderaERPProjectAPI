namespace Application.StockItem.Dtos.Responce;

public class BarcodeLookupResponse
{
    public bool Found { get; set; }

    /// <summary>"company" (the company already has this item) or "catalog" (the system learned it from an earlier entry).</summary>
    public string? Source { get; set; }
    public string? Name { get; set; }
    public int? Type { get; set; }
    public int? Unit { get; set; }
    public bool ExistsInCompany { get; set; }
    public int? ExistingStockItemId { get; set; }
}
