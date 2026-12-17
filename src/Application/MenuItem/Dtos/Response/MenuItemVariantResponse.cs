namespace Application.MenuItems.Dtos;

public class MenuItemVariantResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = default!;
    public decimal Price { get; set; }
    public decimal Factor { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
}
