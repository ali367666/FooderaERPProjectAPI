using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Sync.Dtos.Request;
using Application.Sync.Commands.RefreshLicense;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Sync.Commands.DownloadCloudData;

public class DownloadCloudDataCommandHandler : IRequestHandler<DownloadCloudDataCommand>
{
    private readonly ILocalSyncRepository _local;
    private readonly ICloudSyncClient _cloud;
    private readonly ISyncSnapshotRepository _snapshots;
    private readonly ICloudFileMirror _files;
    private readonly IDeviceAccessService _access;
    private readonly IMediator _mediator;
    private readonly ILogger<DownloadCloudDataCommandHandler> _logger;

    public DownloadCloudDataCommandHandler(
        ILocalSyncRepository local,
        ICloudSyncClient cloud,
        ISyncSnapshotRepository snapshots,
        ICloudFileMirror files,
        IDeviceAccessService access,
        IMediator mediator,
        ILogger<DownloadCloudDataCommandHandler> logger)
    {
        _mediator = mediator;
        _logger = logger;
        _local = local;
        _cloud = cloud;
        _snapshots = snapshots;
        _files = files;
        _access = access;
    }

    public async Task Handle(DownloadCloudDataCommand request, CancellationToken cancellationToken)
    {
        var state = await _local.GetStateAsync(cancellationToken);
        if (state is null)
            return;

        try
        {
            var ask = new SnapshotRequest
            {
                SchemaVersion = _snapshots.SchemaVersion,
                Hashes = _local.ReadHashes(state),
                IncludeBranchData = state.LastDownloadAtUtc is null,
                AppliedResetMarkId = state.AppliedResetMarkId
            };
            var snapshot = await _cloud.GetSnapshotAsync(state.CloudUrl, _local.ReadToken(state), ask, cancellationToken);

            // The company's data was reset: clear what is here, then take everything afresh.
            if (state.LastDownloadAtUtc is not null && snapshot.ResetMarkId > state.AppliedResetMarkId)
            {
                await _local.ApplyResetAsync(snapshot, cancellationToken);
                _access.Invalidate(snapshot.CompanyId);
                ask.Hashes = new();
                ask.AppliedResetMarkId = snapshot.ResetMarkId;
                snapshot = await _cloud.GetSnapshotAsync(state.CloudUrl, _local.ReadToken(state), ask, cancellationToken);
            }

            await _local.ApplySnapshotAsync(snapshot, cancellationToken);
            if (snapshot.Tables.Count > 0)
                _access.Invalidate(snapshot.CompanyId);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            await _local.RecordDownloadErrorAsync(ex.Message, cancellationToken);
            throw;
        }

        try
        {
            await _mediator.Send(new RefreshLicenseCommand(), cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // The data has arrived; the licence is asked for again next time.
            _logger.LogWarning(ex, "The licence could not be refreshed from the cloud.");
        }

        // Looked for every time, so a picture that could not be fetched is tried again.
        await _files.DownloadMissingAsync(await _local.GetFileAddressesAsync(cancellationToken), cancellationToken);
    }
}
