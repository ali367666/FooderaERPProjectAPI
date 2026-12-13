using Application.MenuCategories.Dtos;
using MediatR;

namespace Application.MenuCategories.Queries.GetAll;

public record GetAllMenuCategoriesQuery() : IRequest<List<MenuCategoryResponse>> , Application.Common.Caching.ICachedQuery
{
    public string CacheKey => "all";

    // Dropped the moment any of these is saved; the duration is only a safety net.
    public TimeSpan CacheDuration => TimeSpan.FromMinutes(10);

    public IReadOnlyCollection<string> CacheTags => new[]
    {
        nameof(Domain.Entities.MenuCategory),
    };
}