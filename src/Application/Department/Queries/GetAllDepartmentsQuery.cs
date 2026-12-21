using Application.Common.Responce;
using Application.Departments.Dtos;
using MediatR;

namespace Application.Departments.Queries.GetAll;

public record GetAllDepartmentsQuery(int CompanyId)
    : IRequest<BaseResponse<List<DepartmentResponse>>>, Application.Common.Caching.ICachedQuery
{
    public string CacheKey => "all";

    public int? CacheCompanyId => CompanyId;

    // Dropped the moment any of these is saved; the duration is only a safety net.
    public TimeSpan CacheDuration => TimeSpan.FromMinutes(10);

    public IReadOnlyCollection<string> CacheTags => new[]
    {
        nameof(Domain.Entities.Department),
        nameof(Domain.Entities.Employee),
    };
}