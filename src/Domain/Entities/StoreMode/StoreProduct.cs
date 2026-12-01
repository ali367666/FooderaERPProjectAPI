using Domain.Common;
using Domain.Enums;

namespace Domain.Entities.StoreMode;

/// <summary>
/// A product the store sells. Its stock per warehouse lives in <see cref="StoreStockBalance"/> and every
/// change of it in <see cref="StoreStockMovement"/>. Prices include VAT.
/// </summary>
public class StoreProduct : CompanyEntity<int>
{
    public string Name { get; set; } = default!;
    public string? Sku { get; set; }

    public int? CategoryId { get; set; }
    public StoreCategory? Category { get; set; }
    public string? Brand { get; set; }

    public UnitOfMeasure Unit { get; set; } = UnitOfMeasure.Piece;

    public decimal PurchasePrice { get; set; }
    public decimal SalePrice { get; set; }
    public decimal? WholesalePrice { get; set; }

    /// <summary>Promotion price; applies between the two dates (either may be open).</summary>
    public decimal? CampaignPrice { get; set; }
    public DateTime? CampaignFromUtc { get; set; }
    public DateTime? CampaignToUtc { get; set; }

    /// <summary>What the till charges now: the campaign price while it runs, otherwise the sale price.</summary>
    public decimal EffectivePrice(DateTime nowUtc)
        => CampaignPrice is { } c && (CampaignFromUtc is null || CampaignFromUtc <= nowUtc) && (CampaignToUtc is null || CampaignToUtc >= nowUtc)
            ? c
            : SalePrice;

    /// <summary>VAT included in the sale price, in percent; null or 0 means none.</summary>
    public decimal? VatPercent { get; set; }

    /// <summary>Weighted average cost per unit (AZN); what a sale snapshots as its cost.</summary>
    public decimal AverageCost { get; set; }

    /// <summary>Stock below this raises a low-stock warning.</summary>
    public decimal MinimumStock { get; set; }

    /// <summary>True when every unit carries its own IMEI / serial number.</summary>
    public bool TracksSerial { get; set; }

    /// <summary>False keeps this product out of the base on which bonus is earned.</summary>
    public bool EarnsBonus { get; set; } = true;

    public string? ImageUrl { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<StoreProductBarcode> Barcodes { get; set; } = new List<StoreProductBarcode>();
}
