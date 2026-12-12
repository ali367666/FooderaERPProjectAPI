using Application.Discounts.Dtos;
using MediatR;

namespace Application.Discounts.Queries;

public class GetAllDiscountsQuery : IRequest<List<DiscountResponse>>, Application.Common.Caching.ICachedQuery
{
    public string CacheKey => "all";

    // Dropped the moment any of these is saved; the duration is only a safety net.
    public TimeSpan CacheDuration => TimeSpan.FromMinutes(10);

    public IReadOnlyCollection<string> CacheTags => new[]
    {
        nameof(Domain.Entities.Discount),
    };
}
