using Application.AuditLogs.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Responce;
using MediatR;

namespace Application.AuditLogs.Queries.GetPage;

public class GetAuditLogPageQueryHandler
    : IRequestHandler<GetAuditLogPageQuery, BaseResponse<AuditLogPageResponse>>
{
    private const int MaxPageSize = 200;

    private readonly IAuditLogRepository _auditLogRepository;
    private readonly ICurrentUserService _currentUserService;

    public GetAuditLogPageQueryHandler(
        IAuditLogRepository auditLogRepository,
        ICurrentUserService currentUserService)
    {
        _auditLogRepository = auditLogRepository;
        _currentUserService = currentUserService;
    }

    public async Task<BaseResponse<AuditLogPageResponse>> Handle(
        GetAuditLogPageQuery request,
        CancellationToken cancellationToken)
    {
        var filter = request.Filter;
        filter.Page = Math.Max(1, filter.Page);
        filter.PageSize = Math.Clamp(filter.PageSize, 1, MaxPageSize);

        // A tenant only ever sees its own company; the SuperAdmin may pick one or see everything.
        if (!_currentUserService.IsSuperAdmin)
            filter.CompanyId = _currentUserService.CompanyId;
        else if (filter.CompanyId is <= 0)
            filter.CompanyId = null;

        var (items, total) = await _auditLogRepository.GetPageAsync(filter, cancellationToken);

        return BaseResponse<AuditLogPageResponse>.Ok(new AuditLogPageResponse
        {
            Items = items.Select(AuditLogUserMapper.ToResponse).ToList(),
            TotalCount = total,
            Page = filter.Page,
            PageSize = filter.PageSize,
        });
    }
}
