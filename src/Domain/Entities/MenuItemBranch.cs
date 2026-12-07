using Domain.Common;

namespace Domain.Entities;

/// <summary>A branch whose menu has the product. A product with no rows is on the menu of every branch.</summary>
public class MenuItemBranch : CompanyEntity<int>
{
    public int MenuItemId { get; set; }
    public MenuItem MenuItem { get; set; } = default!;
    public int RestaurantId { get; set; }
}
