using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Sync.Dtos.Response;
using MediatR;

namespace Application.Sync.Queries.GetSnapshot;

public class GetSnapshotQueryHandler : IRequestHandler<GetSnapshotQuery, SnapshotResponse>
{
    private readonly IBranchServerRepository _servers;
    private readonly ISyncSnapshotRepository _snapshots;
    private readonly IDeploymentInfo _deployment;

    public GetSnapshotQueryHandler(
        IBranchServerRepository servers, ISyncSnapshotRepository snapshots, IDeploymentInfo deployment)
    {
        _servers = servers;
        _snapshots = snapshots;
        _deployment = deployment;
    }

    public async Task<SnapshotResponse> Handle(GetSnapshotQuery request, CancellationToken cancellationToken)
    {
        var server = _deployment.IsLocal || string.IsNullOrWhiteSpace(request.Token)
            ? null
            : await _servers.GetActiveByTokenHashAsync(SecretHash.Sha256Hex(request.Token), cancellationToken);
        if (server is null)
            throw new BadRequestException("Server tanınmadı və ya bağlanıb.");

        if (request.Request.SchemaVersion != _snapshots.SchemaVersion)
            throw new BadRequestException("Restoran serverinin versiyası buluddakı ilə eyni deyil. Restoran serverini yeniləyin.");

        server.LastSeenAtUtc = DateTime.UtcNow;
        await _servers.SaveChangesAsync(cancellationToken);

        // The company comes from the server's own record, never from the request.
        // Read before the tables: a reset made in between is acted on next time, never skipped.
        var marks = new SnapshotResponse { CompanyId = server.CompanyId };
        await _snapshots.AddResetMarksAsync(marks, request.Request.AppliedResetMarkId, cancellationToken);

        var snapshot = await _snapshots.ReadAsync(
            server.CompanyId, request.Request.IncludeBranchData ? server.RestaurantId : null,
            request.Request.Hashes, cancellationToken);
        snapshot.ResetMarkId = marks.ResetMarkId;
        snapshot.ResetCatalogs = marks.ResetCatalogs;
        snapshot.ResetFull = marks.ResetFull;
        return snapshot;
    }
}
