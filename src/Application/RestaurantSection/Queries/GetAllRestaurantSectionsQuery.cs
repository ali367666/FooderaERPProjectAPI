using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.RestaurantSection.Dtos;
using MediatR;

namespace Application.RestaurantSection.Queries;

public record GetAllRestaurantSectionsQuery(int RestaurantId) : IRequest<List<RestaurantSectionResponse>> , Application.Common.Caching.ICachedQuery
{
    public string CacheKey => RestaurantId.ToString();

    // The list is looked up under the branch's company; a SuperAdmin may look at any branch, so their answer is not kept.
    public bool CacheOnlyWithCompany => true;

    // Dropped the moment any of these is saved; the duration is only a safety net.
    public TimeSpan CacheDuration => TimeSpan.FromMinutes(10);

    public IReadOnlyCollection<string> CacheTags => new[]
    {
        nameof(Domain.Entities.RestaurantSection),
    };
}
