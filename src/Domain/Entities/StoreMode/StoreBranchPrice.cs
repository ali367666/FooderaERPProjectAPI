using Domain.Common;

namespace Domain.Entities.StoreMode;

/// <summary>A branch's own sale price for a product (the branch price list); without a row the product's normal sale price applies.</summary>
public class StoreBranchPrice : CompanyEntity<int>
{
    public int RestaurantId { get; set; }

    public int StoreProductId { get; set; }
    public StoreProduct StoreProduct { get; set; } = default!;

    public decimal SalePrice { get; set; }
}
