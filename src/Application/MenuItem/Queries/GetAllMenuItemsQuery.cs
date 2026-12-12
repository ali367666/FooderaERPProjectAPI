using Application.MenuItems.Dtos;
using MediatR;

namespace Application.MenuItems.Queries.GetAll;

public record GetAllMenuItemsQuery() : IRequest<List<MenuItemResponse>> , Application.Common.Caching.ICachedQuery
{
    public string CacheKey => "all";

    // Dropped the moment any of these is saved; the duration is only a safety net.
    public TimeSpan CacheDuration => TimeSpan.FromMinutes(10);

    public IReadOnlyCollection<string> CacheTags => new[]
    {
        nameof(Domain.Entities.MenuItem),
        nameof(Domain.Entities.MenuCategory),
        nameof(Domain.Entities.MenuItemType),
        nameof(Domain.Entities.MenuItemBranch),
        nameof(Domain.Entities.Printer),
        nameof(Domain.Entities.WarehouseAndStock.StockItem),
    };
}