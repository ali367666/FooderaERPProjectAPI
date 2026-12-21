using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using MediatR;

namespace Application.Sync.Commands.ReportSecurityAlert;

/// <summary>A restaurant's server tells the cloud about wrong keys or a locked computer.</summary>
public class ReportSecurityAlertCommandHandler : IRequestHandler<ReportSecurityAlertCommand>
{
    private readonly IBranchServerRepository _servers;
    private readonly IDeploymentInfo _deployment;
    private readonly ISecurityAlert _alert;

    public ReportSecurityAlertCommandHandler(IBranchServerRepository servers, IDeploymentInfo deployment, ISecurityAlert alert)
    {
        _servers = servers;
        _deployment = deployment;
        _alert = alert;
    }

    public async Task Handle(ReportSecurityAlertCommand request, CancellationToken cancellationToken)
    {
        var server = _deployment.IsLocal || string.IsNullOrWhiteSpace(request.Token)
            ? null
            : await _servers.GetActiveByTokenHashAsync(SecretHash.Sha256Hex(request.Token), cancellationToken);
        if (server is null)
            throw new BadRequestException("Server tanınmadı və ya bağlanıb.");

        var what = request.Request.What ?? "";
        var ip = request.Request.IpAddress;
        await _alert.ReportAsync($"{server.Name} (filial #{server.RestaurantId}): {(what.Length > 150 ? what[..150] : what)}",
            ip is { Length: > 45 } ? ip[..45] : ip, cancellationToken);
    }
}
