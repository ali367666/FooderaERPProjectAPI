using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Sync.Dtos.Response;
using MediatR;

namespace Application.Sync.Commands.ReceiveChanges;

public class ReceiveChangesCommandHandler : IRequestHandler<ReceiveChangesCommand, UploadResponse>
{
    private const int MaxChanges = 1000;

    private readonly IBranchServerRepository _servers;
    private readonly ISyncUploadRepository _uploads;
    private readonly ISyncSnapshotRepository _snapshots;
    private readonly IDeploymentInfo _deployment;

    public ReceiveChangesCommandHandler(
        IBranchServerRepository servers,
        ISyncUploadRepository uploads,
        ISyncSnapshotRepository snapshots,
        IDeploymentInfo deployment)
    {
        _servers = servers;
        _uploads = uploads;
        _snapshots = snapshots;
        _deployment = deployment;
    }

    public async Task<UploadResponse> Handle(ReceiveChangesCommand request, CancellationToken cancellationToken)
    {
        var server = _deployment.IsLocal || string.IsNullOrWhiteSpace(request.Token)
            ? null
            : await _servers.GetActiveByTokenHashAsync(SecretHash.Sha256Hex(request.Token), cancellationToken);
        if (server is null)
            throw new BadRequestException("Server tanınmadı və ya bağlanıb.");

        if (request.Request.SchemaVersion != _snapshots.SchemaVersion)
            throw new BadRequestException("Restoran serverinin versiyası buluddakı ilə eyni deyil. Restoran serverini yeniləyin.");
        if (request.Request.Changes.Count > MaxChanges)
            throw new BadRequestException("Bir dəfəyə çox sayda dəyişiklik göndərilib.");

        // Records from before a data reset must not come back; the server clears them on its next download.
        if (request.Request.AppliedResetMarkId < await _snapshots.LatestResetMarkIdAsync(server.CompanyId, cancellationToken))
            throw new BadRequestException("Şirkətin datası sıfırlanıb. Restoran serveri əvvəlcə yenilənəcək.");

        server.LastSeenAtUtc = DateTime.UtcNow;
        await _servers.SaveChangesAsync(cancellationToken);

        return new UploadResponse
        {
            Rejected = await _uploads.ApplyAsync(server, request.Request.Changes, cancellationToken)
        };
    }
}
