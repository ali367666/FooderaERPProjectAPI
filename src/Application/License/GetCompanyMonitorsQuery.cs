using MediatR;

namespace Application.License;

public record GetCompanyMonitorsQuery(int CompanyId) : IRequest<List<CompanyMonitorResponse>>;
