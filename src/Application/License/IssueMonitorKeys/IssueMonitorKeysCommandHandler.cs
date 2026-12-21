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
    private readonly ILicenseKeyService _keys;
    private readonly ICurrentUserService _currentUser;

    public IssueMonitorKeysCommandHandler(ICompanyRepository companies, ILicenseKeyService keys, ICurrentUserService currentUser)
    {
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
        if (count is < 1 or > MaxAtOnce)
            throw new BadRequestException($"Monitor sayı 1 ilə {MaxAtOnce} arasında olmalıdır.");
        var company = await _companies.GetByIdAsync(request.CompanyId, cancellationToken)
            ?? throw new NotFoundException("Şirkət tapılmadı.");

        var now = DateTime.UtcNow;
        return new MonitorKeysResponse
        {
            Keys = Enumerable.Range(0, count)
                .Select(_ => _keys.IssueMonitor(new MonitorKeyPayload(company.CompanyCode, Guid.NewGuid().ToString("N"), now + EnterWithin, now)))
                .ToList()
        };
    }
}
