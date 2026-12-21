using MediatR;

namespace Application.License;

public record IssueMonitorKeysCommand(int CompanyId, IssueMonitorKeysRequest Request) : IRequest<MonitorKeysResponse>;
