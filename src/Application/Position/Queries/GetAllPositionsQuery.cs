using Application.Common.Responce;
using Application.Position.Dtos;
using MediatR;

namespace Application.Positions.Queries.GetAll;

public record GetAllPositionsQuery(int CompanyId) : IRequest<BaseResponse<List<PositionResponse>>>, Application.Common.Caching.ICachedQuery
{
    public string CacheKey => "all";

    public int? CacheCompanyId => CompanyId;

    // Dropped the moment any of these is saved; the duration is only a safety net.
    public TimeSpan CacheDuration => TimeSpan.FromMinutes(10);

    public IReadOnlyCollection<string> CacheTags => new[]
    {
        nameof(Domain.Entities.Position),
        nameof(Domain.Entities.Department),
        nameof(Domain.Entities.Company),
    };
}