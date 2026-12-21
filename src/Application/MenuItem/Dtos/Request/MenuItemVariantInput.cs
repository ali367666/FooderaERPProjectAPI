namespace Application.MenuItems.Dtos;

public class MenuItemVariantInput
{
    /// <summary>The size that already exists (kept, so the orders that point at it stay linked); empty for a new one.</summary>
    public int? Id { get; set; }
    public string Name { get; set; } = default!;
    public decimal Price { get; set; }
    public decimal Factor { get; set; } = 1m;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}
