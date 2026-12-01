using Domain.Common;

namespace Domain.Entities.StoreMode;

/// <summary>One scan code of a product; a product may have several. A code is unique within the company.</summary>
public class StoreProductBarcode : CompanyEntity<int>
{
    public int StoreProductId { get; set; }
    public StoreProduct StoreProduct { get; set; } = default!;

    public string Barcode { get; set; } = default!;
    public bool IsPrimary { get; set; }
}
