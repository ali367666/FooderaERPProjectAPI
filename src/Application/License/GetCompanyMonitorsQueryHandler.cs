using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.License;

public class GetCompanyMonitorsQueryHandler : IRequestHandler<GetCompanyMonitorsQuery, List<CompanyMonitorResponse>>
{
    private readonly IWorkstationRepository _workstations;
    private readonly ICurrentUserService _currentUser;

    public GetCompanyMonitorsQueryHandler(IWorkstationRepository workstations, ICurrentUserService currentUser)
    {
        _workstations = workstations;
        _currentUser = currentUser;
    }

    public async Task<List<CompanyMonitorResponse>> Handle(GetCompanyMonitorsQuery request, CancellationToken cancellationToken)
    {
        LicenseMapping.EnsureSuperAdmin(_currentUser);
        var terminals = await _workstations.GetAllByCompanyAsync(request.CompanyId, null, cancellationToken);
        return terminals.Where(x => x.IsActive)
            .Select(x => new CompanyMonitorResponse { Id = x.Id, Name = x.Name, BranchName = x.Restaurant?.Name })
            .OrderBy(x => x.BranchName).ThenBy(x => x.Name)
            .ToList();
    }
}
