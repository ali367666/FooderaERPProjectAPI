using Application.Common.Responce;
using Application.Warehouse.Dtos.Response;
using MediatR;

namespace Application.Warehouse.Queries.GetAll;

public record GetAllWarehousesQuery(int? CompanyId = null) : IRequest<BaseResponse<List<WarehouseResponse>>>, Application.Common.Caching.ICachedQuery
{
    public string CacheKey => "all";

    public int? CacheCompanyId => CompanyId;

    public bool CacheOnlyWithCompany => true;

    // Dropped the moment any of these is saved; the duration is only a safety net.
    public TimeSpan CacheDuration => TimeSpan.FromMinutes(10);

    public IReadOnlyCollection<string> CacheTags => new[]
    {
        nameof(Domain.Entities.Warehouse),
        nameof(Domain.Entities.Restaurant),
        nameof(Domain.Entities.Employee),
        nameof(Domain.Entities.User),
        nameof(Domain.Entities.Company),
    };
}