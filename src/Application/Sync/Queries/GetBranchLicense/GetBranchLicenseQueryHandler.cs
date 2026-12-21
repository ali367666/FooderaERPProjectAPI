using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Sync.Dtos.Response;
using MediatR;

namespace Application.Sync.Queries.GetBranchLicense;

public class GetBranchLicenseQueryHandler : IRequestHandler<GetBranchLicenseQuery, BranchLicenseResponse>
{
    private readonly IBranchServerRepository _servers;
    private readonly ILicenseRepository _licenses;
    private readonly ICompanyRepository _companies;
    private readonly ILicenseKeyService _keys;
    private readonly IDeploymentInfo _deployment;

    public GetBranchLicenseQueryHandler(
        IBranchServerRepository servers,
        ILicenseRepository licenses,
        ICompanyRepository companies,
        ILicenseKeyService keys,
        IDeploymentInfo deployment)
    {
        _servers = servers;
        _licenses = licenses;
        _companies = companies;
        _keys = keys;
        _deployment = deployment;
    }

    public async Task<BranchLicenseResponse> Handle(GetBranchLicenseQuery request, CancellationToken cancellationToken)
    {
        var server = _deployment.IsLocal || string.IsNullOrWhiteSpace(request.Token)
            ? null
            : await _servers.GetActiveByTokenHashAsync(SecretHash.Sha256Hex(request.Token), cancellationToken);
        if (server is null)
            throw new BadRequestException("Server tanınmadı və ya bağlanıb.");

        var response = new BranchLicenseResponse();
        if (!_keys.CanIssue)
            return response;

        var company = await _companies.GetByIdAsync(server.CompanyId, cancellationToken);
        var license = await _licenses.GetByCompanyIdAsync(server.CompanyId, cancellationToken);
        if (company is null || license?.RemoteAccessExpiresAtUtc is not { } paidUntil || paidUntil <= DateTime.UtcNow)
            return response;

        response.LicenseKey = _keys.Issue(new LicenseKeyPayload(
            company.CompanyCode,
            company.Name,
            license.DeploymentType.ToString(),
            license.RemoteAccessEnabled,
            license.OfflineModeEnabled,
            paidUntil,
            DateTime.UtcNow));
        return response;
    }
}
