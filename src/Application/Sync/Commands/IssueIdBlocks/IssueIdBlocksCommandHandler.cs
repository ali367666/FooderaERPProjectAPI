using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Sync.Dtos.Response;
using MediatR;

namespace Application.Sync.Commands.IssueIdBlocks;

public class IssueIdBlocksCommandHandler : IRequestHandler<IssueIdBlocksCommand, List<IdBlockResponse>>
{
    private readonly IBranchServerRepository _servers;
    private readonly IDeploymentInfo _deployment;

    public IssueIdBlocksCommandHandler(IBranchServerRepository servers, IDeploymentInfo deployment)
    {
        _servers = servers;
        _deployment = deployment;
    }

    public async Task<List<IdBlockResponse>> Handle(IssueIdBlocksCommand request, CancellationToken cancellationToken)
    {
        var server = _deployment.IsLocal || string.IsNullOrWhiteSpace(request.Token)
            ? null
            : await _servers.GetActiveByTokenHashAsync(SecretHash.Sha256Hex(request.Token), cancellationToken);
        if (server is null)
            throw new BadRequestException("Server tanınmadı və ya bağlanıb.");

        server.LastSeenAtUtc = DateTime.UtcNow;
        await _servers.SaveChangesAsync(cancellationToken);

        return await _servers.AllocateIdBlocksAsync(server.Id, request.Request.Tables, perTable: 1, cancellationToken);
    }
}
