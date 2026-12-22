using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.License;

/// <summary>One signed key per monitor. The platform keeps the private key, so only it can make more.</summary>
public class IssueMonitorKeysCommandHandler : IRequestHandler<IssueMonitorKeysCommand, MonitorKeysResponse>
{
    private const int MaxAtOnce = 50;
    public static readonly TimeSpan EnterWithin = TimeSpan.FromMinutes(30);

    private readonly ICompanyRepository _companies;
    private readonly IWorkstationRepository _workstations;
    private readonly ILicenseKeyService _keys;
    private readonly ICurrentUserService _currentUser;

    public IssueMonitorKeysCommandHandler(ICompanyRepository companies, ILicenseKeyService keys, ICurrentUserService currentUser,
        IWorkstationRepository workstations)
    {
        _workstations = workstations;
        _companies = companies;
        _keys = keys;
        _currentUser = currentUser;
    }

    public async Task<MonitorKeysResponse> Handle(IssueMonitorKeysCommand request, CancellationToken cancellationToken)
    {
        LicenseMapping.EnsureSuperAdmin(_currentUser);

        if (!_keys.CanIssue)
            throw new BadRequestException("Bu serverdə açar yaratmaq mümkün deyil (gizli açar yoxdur).");
        var count = request.Request.Count;
        var ids = (request.Request.WorkstationIds ?? new()).Distinct().ToList();
        if (count < 0 || count + ids.Count is < 1 or > MaxAtOnce)
            throw new BadRequestException($"Monitor sayı 1 ilə {MaxAtOnce} arasında olmalıdır.");
        var company = await _companies.GetByIdAsync(request.CompanyId, cancellationToken)
            ?? throw new NotFoundException("Şirkət tapılmadı.");

        var terminals = new List<Domain.Entities.Workstation>();
        foreach (var id in ids)
            terminals.Add(await _workstations.GetByIdAsync(id, company.Id, cancellationToken)
                ?? throw new NotFoundException("POS terminalı tapılmadı."));

        var now = DateTime.UtcNow;
        IssuedMonitorKey Issue(string? monitor, string? branch) => new()
        {
            Key = _keys.IssueMonitor(new MonitorKeyPayload(
                company.CompanyCode, Guid.NewGuid().ToString("N"), now + EnterWithin, now, monitor, branch)),
            MonitorName = monitor,
            BranchName = branch,
        };

        return new MonitorKeysResponse
        {
            Keys = terminals.Select(x => Issue(x.Name, x.Restaurant?.Name))
                .Concat(Enumerable.Range(0, count).Select(_ => Issue(null, null)))
                .ToList()
        };
    }
}
