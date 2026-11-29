using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

public class StoreProductResponse
{
    /// <summary>Set when a weighed-goods barcode was scanned: the weight/amount encoded in it, in the product's unit.</summary>
    public decimal? ScannedQuantity { get; set; }

    /// <summary>What the till charges now (campaign price while it runs, else the sale price).</summary>
    public decimal EffectivePrice { get; set; }


    public int Id { get; set; }
    public string Name { get; set; } = default!;
    public string? Sku { get; set; }
    public string? PrimaryBarcode { get; set; }
    public List<string> Barcodes { get; set; } = new();
    public int? CategoryId { get; set; }
    public string? CategoryName { get; set; }
    public string? Brand { get; set; }
    public UnitOfMeasure Unit { get; set; }
    public decimal PurchasePrice { get; set; }
    public decimal SalePrice { get; set; }
    public decimal? WholesalePrice { get; set; }
    public decimal? CampaignPrice { get; set; }
    public DateTime? CampaignFromUtc { get; set; }
    public DateTime? CampaignToUtc { get; set; }
    public decimal? VatPercent { get; set; }
    public decimal AverageCost { get; set; }
    public decimal MinimumStock { get; set; }
    public bool TracksSerial { get; set; }
    public bool EarnsBonus { get; set; } = true;
    public string? ImageUrl { get; set; }
    public bool IsActive { get; set; }

    /// <summary>Quantity in the warehouse asked for (the till's warehouse on the POS); null when none was asked.</summary>
    public decimal? Stock { get; set; }

    /// <summary>Supplier of the latest confirmed purchase of this product; filled on the product list only.</summary>
    public string? SupplierName { get; set; }
}
