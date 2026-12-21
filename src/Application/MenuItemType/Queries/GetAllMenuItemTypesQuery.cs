using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.MenuItemType.Commands;
using Application.MenuItemType.Dtos;
using MediatR;

namespace Application.MenuItemType.Queries;

public record GetAllMenuItemTypesQuery : IRequest<List<MenuItemTypeResponse>> , Application.Common.Caching.ICachedQuery
{
    public string CacheKey => "all";

    // Dropped the moment any of these is saved; the duration is only a safety net.
    public TimeSpan CacheDuration => TimeSpan.FromMinutes(10);

    public IReadOnlyCollection<string> CacheTags => new[]
    {
        nameof(Domain.Entities.MenuItemType),
    };
}
