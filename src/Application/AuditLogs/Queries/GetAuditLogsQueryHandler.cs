using Application.AuditLogs;
using Application.AuditLogs.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Responce;
using MediatR;

namespace Application.AuditLogs.Queries.GetAll;

public class GetAuditLogsQueryHandler
    : IRequestHandler<GetAuditLogsQuery, BaseResponse<List<AuditLogResponse>>>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly ICurrentUserService _currentUserService;

    public GetAuditLogsQueryHandler(
        IAuditLogRepository auditLogRepository,
        ICurrentUserService currentUserService)
    {
        _auditLogRepository = auditLogRepository;
        _currentUserService = currentUserService;
    }

    public async Task<BaseResponse<List<AuditLogResponse>>> Handle(
        GetAuditLogsQuery request,
        CancellationToken cancellationToken)
    {
        // A tenant Admin only ever sees their own company's audit trail — platform-level entries
        // (CompanyId null) and other tenants' entries must never leak. SuperAdmin can target one
        // company via CompanyId, or omit it to see everything.
        int? companyId = !_currentUserService.IsSuperAdmin
            ? _currentUserService.CompanyId
            : request.CompanyId is > 0 ? request.CompanyId : null;

        var logs = await _auditLogRepository.GetAllAsync(
            request.EntityName,
            request.EntityId,
            request.ActionType,
            request.UserId,
            request.FromUtc,
            request.ToUtc,
            request.Search,
            companyId,
            cancellationToken);

        var response = logs.Select(AuditLogUserMapper.ToResponse).ToList();

        return BaseResponse<List<AuditLogResponse>>.Ok(response);
    }
}