using Application.Sync.Dtos.Request;
using MediatR;

namespace Application.Sync.Commands.ReportSecurityAlert;

public record ReportSecurityAlertCommand(string Token, SecurityAlertRequest Request) : IRequest;
