using Domain.Common;

namespace Domain.Entities.StoreMode;

public class StorePurchaseLine : BaseEntity<int>
{
    public int StorePurchaseId { get; set; }
    public StorePurchase StorePurchase { get; set; } = default!;

    public int StoreProductId { get; set; }
    public StoreProduct StoreProduct { get; set; } = default!;

    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }

    /// <summary>Discount on the line, in percent.</summary>
    public decimal DiscountPercent { get; set; }
    public decimal VatPercent { get; set; }

    /// <summary>Quantity times price less the discount, VAT included.</summary>
    public decimal LineTotal { get; set; }

    /// <summary>What one unit really cost after the discount: the figure the average cost is worked from.</summary>
    public decimal NetUnitCost { get; set; }

    /// <summary>Serial / IMEI numbers received on this line (for tracked products), comma separated.</summary>
    public string? SerialNumbers { get; set; }
}
