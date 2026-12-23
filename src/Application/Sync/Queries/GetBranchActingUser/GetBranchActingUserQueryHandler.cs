using System.Security.Claims;
using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Application.Sync.Queries.GetBranchActingUser;

public class GetBranchActingUserQueryHandler : IRequestHandler<GetBranchActingUserQuery, List<Claim>>
{
    private readonly IBranchServerRepository _servers;
    private readonly ISyncSnapshotRepository _snapshots;
    private readonly IDeploymentInfo _deployment;
    private readonly IAuthTokenIssuer _issuer;
    private readonly UserManager<User> _users;

    public GetBranchActingUserQueryHandler(
        IBranchServerRepository servers,
        ISyncSnapshotRepository snapshots,
        IDeploymentInfo deployment,
        IAuthTokenIssuer issuer,
        UserManager<User> users)
    {
        _servers = servers;
        _snapshots = snapshots;
        _deployment = deployment;
        _issuer = issuer;
        _users = users;
    }

    public async Task<List<Claim>> Handle(GetBranchActingUserQuery request, CancellationToken cancellationToken)
    {
        var server = _deployment.IsLocal || string.IsNullOrWhiteSpace(request.Token)
            ? null
            : await _servers.GetActiveByTokenHashAsync(SecretHash.Sha256Hex(request.Token), cancellationToken);
        if (server is null)
            throw new BadRequestException("Server tanınmadı və ya bağlanıb.");
        if (request.SchemaVersion != _snapshots.SchemaVersion)
            throw new BadRequestException("Restoran serverinin versiyası buluddakı ilə eyni deyil. Restoran serverini yeniləyin.");

        // Never anyone outside the server's own company, and never the platform's account.
        var user = await _users.FindByIdAsync(request.UserId.ToString());
        if (user is null || user.CompanyId != server.CompanyId || !user.IsActive
            || await _users.IsInRoleAsync(user, AppRoles.SuperAdmin))
            throw new BadRequestException("Bu hesab buludda tapılmadı və ya deaktivdir.");

        return await _issuer.ClaimsForAsync(user, cancellationToken);
    }
}
