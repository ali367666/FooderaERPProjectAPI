using Application.StoreMode.Dtos.Response;
using Domain.Entities.StoreMode;

namespace Application.StoreMode.Catalog;

/// <summary>What the handlers split from this feature share.</summary>
public abstract class StoreCategoryHandlerBase
{
    protected static StoreCategoryResponse Map(StoreCategory c) => new()
    {
        Id = c.Id,
        Name = c.Name,
        ParentCategoryId = c.ParentCategoryId,
        IsActive = c.IsActive,
        EarnsBonus = c.EarnsBonus,
    };
}
