namespace Application.StoreMode.Dtos.Response;

// ---- Catalog -------------------------------------------------------------------------------

public class StoreCategoryResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = default!;
    public int? ParentCategoryId { get; set; }
    public bool IsActive { get; set; }
    public bool EarnsBonus { get; set; } = true;
}
