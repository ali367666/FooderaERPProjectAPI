using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using MediatR;

namespace Application.Sync.Queries.GetReleasePackage;

public class GetReleasePackageQueryHandler : IRequestHandler<GetReleasePackageQuery, Stream>
{
    private readonly IBranchServerRepository _servers;
    private readonly IReleaseStore _releases;
    private readonly IDeploymentInfo _deployment;

    public GetReleasePackageQueryHandler(
        IBranchServerRepository servers, IReleaseStore releases, IDeploymentInfo deployment)
    {
        _servers = servers;
        _releases = releases;
        _deployment = deployment;
    }

    public async Task<Stream> Handle(GetReleasePackageQuery request, CancellationToken cancellationToken)
    {
        var server = _deployment.IsLocal || string.IsNullOrWhiteSpace(request.Token)
            ? null
            : await _servers.GetActiveByTokenHashAsync(SecretHash.Sha256Hex(request.Token), cancellationToken);
        if (server is null)
            throw new BadRequestException("Server tanınmadı və ya bağlanıb.");

        return _releases.OpenPackage() ?? throw new NotFoundException("Yeniləmə paketi yoxdur.");
    }
}
