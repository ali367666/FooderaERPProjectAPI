using Domain.Enums;

namespace Application.StoreMode.Dtos.Request;

public class SaveStoreProductRequest
{
    public string Name { get; set; } = default!;
    public string? Sku { get; set; }

    /// <summary>All scan codes of the product; the first is the primary one.</summary>
    public List<string> Barcodes { get; set; } = new();
    public int? CategoryId { get; set; }
    public string? Brand { get; set; }
    public UnitOfMeasure Unit { get; set; } = UnitOfMeasure.Piece;
    public decimal PurchasePrice { get; set; }
    public decimal SalePrice { get; set; }
    public decimal? WholesalePrice { get; set; }
    public decimal? CampaignPrice { get; set; }
    public DateTime? CampaignFromUtc { get; set; }
    public DateTime? CampaignToUtc { get; set; }
    public decimal? VatPercent { get; set; }
    public decimal MinimumStock { get; set; }
    public bool TracksSerial { get; set; }
    public bool EarnsBonus { get; set; } = true;
    public string? ImageUrl { get; set; }
    public bool IsActive { get; set; } = true;
}
