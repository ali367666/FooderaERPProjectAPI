namespace Application.StoreMode.Dtos.Request;

public class SaveStoreCategoryRequest
{
    public string Name { get; set; } = default!;
    public int? ParentCategoryId { get; set; }
    public bool IsActive { get; set; } = true;
    public bool EarnsBonus { get; set; } = true;
}
