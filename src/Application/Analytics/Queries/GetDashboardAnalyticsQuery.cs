using Application.Analytics.Dtos;
using MediatR;

namespace Application.Analytics.Queries;

public class GetDashboardAnalyticsQuery : IRequest<DashboardAnalyticsResponse>, Application.Common.Caching.ICachedQuery
{
    public string CacheKey => RestaurantId?.ToString() ?? "all";

    public TimeSpan CacheDuration => TimeSpan.FromSeconds(30);

    /// <summary>One branch only; empty = the whole company.</summary>
    public int? RestaurantId { get; init; }
}
