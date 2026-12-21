using Application.Common.Responce;
using Application.Restaurant.Dtos.Responce;
using MediatR;

public record GetAllRestaurantsQuery(int? CompanyId = null) : IRequest<BaseResponse<List<RestaurantResponse>>>, Application.Common.Caching.ICachedQuery
{
    public string CacheKey => "all";

    public int? CacheCompanyId => CompanyId;

    public bool CacheOnlyWithCompany => true;

    // Branch settings and module choices drop it at once. The QR scan counter is not tied to a company, so it can be
    // up to a minute behind.
    public TimeSpan CacheDuration => TimeSpan.FromMinutes(1);

    public IReadOnlyCollection<string> CacheTags => new[]
    {
        nameof(Domain.Entities.Restaurant),
        nameof(Domain.Entities.CompanySettings),
        nameof(Domain.Entities.RestaurantSettings),
    };
}