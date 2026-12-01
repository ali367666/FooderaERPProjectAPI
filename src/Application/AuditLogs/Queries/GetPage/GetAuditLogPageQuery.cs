using Application.AuditLogs.Dtos.Request;
using Application.AuditLogs.Dtos.Response;
using Application.Common.Responce;
using MediatR;

namespace Application.AuditLogs.Queries.GetPage;

public record GetAuditLogPageQuery(AuditLogPageFilter Filter) : IRequest<BaseResponse<AuditLogPageResponse>>;
