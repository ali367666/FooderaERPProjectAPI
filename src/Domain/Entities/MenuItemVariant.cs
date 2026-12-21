using Domain.Common;

namespace Domain.Entities;

/// <summary>
/// One size of a product (Margarita 20 sm / 30 sm / 35 sm): its own price, and the factor the product's recipe is multiplied by
/// when this size is sold. A product with active variants is always sold in one of them.
/// </summary>
public class MenuItemVariant : CompanyEntity<int>
{
    public int MenuItemId { get; set; }
    public MenuItem MenuItem { get; set; } = default!;

    public string Name { get; set; } = default!;
    public decimal Price { get; set; }

    /// <summary>How many times the product's recipe this size uses (1 = the recipe as written).</summary>
    public decimal Factor { get; set; } = 1m;

    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}
