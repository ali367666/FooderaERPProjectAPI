using Domain.Common;

namespace Domain.Entities.StoreMode;

/// <summary>Product category of the store catalog; categories nest through <see cref="ParentCategoryId"/>.</summary>
public class StoreCategory : CompanyEntity<int>
{
    public string Name { get; set; } = default!;
    public int? ParentCategoryId { get; set; }
    public StoreCategory? ParentCategory { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>False: products of this category (and of its sub-categories) never earn bonus.</summary>
    public bool EarnsBonus { get; set; } = true;
}
