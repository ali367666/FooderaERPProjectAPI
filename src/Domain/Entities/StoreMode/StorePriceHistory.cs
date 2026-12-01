using Domain.Common;
using Domain.Enums;

namespace Domain.Entities.StoreMode;

/// <summary>Every change of a product's price: what it was, what it became, when, by whom and why.</summary>
public class StorePriceHistory : CompanyEntity<int>
{
    public int StoreProductId { get; set; }
    public StoreProduct StoreProduct { get; set; } = default!;

    public StorePriceType PriceType { get; set; }
    public decimal? OldPrice { get; set; }
    public decimal NewPrice { get; set; }
    public DateTime EffectiveFromUtc { get; set; } = DateTime.UtcNow;
    public string? Reason { get; set; }
}
