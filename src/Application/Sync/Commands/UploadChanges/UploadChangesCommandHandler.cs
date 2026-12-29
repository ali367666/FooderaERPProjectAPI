using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Sync.Dtos.Request;
using MediatR;

namespace Application.Sync.Commands.UploadChanges;

public class UploadChangesCommandHandler : IRequestHandler<UploadChangesCommand>
{
    private const int BatchSize = 500;
    // A long stretch without internet is caught up over several rounds, so a round never runs for too long.
    private const int BatchesPerRound = 40;

    private readonly ILocalSyncRepository _local;
    private readonly ICloudSyncClient _cloud;
    private readonly ISyncSnapshotRepository _snapshots;

    public UploadChangesCommandHandler(
        ILocalSyncRepository local, ICloudSyncClient cloud, ISyncSnapshotRepository snapshots)
    {
        _local = local;
        _cloud = cloud;
        _snapshots = snapshots;
    }

    public async Task Handle(UploadChangesCommand request, CancellationToken cancellationToken)
    {
        var state = await _local.GetStateAsync(cancellationToken);
        if (state is null)
            return;

        try
        {
            for (var round = 0; round < BatchesPerRound; round++)
            {
                var batch = await _local.ReadBatchAsync(BatchSize, cancellationToken);
                if (batch.EntryIds.Count == 0)
                    break;

                var answer = await _cloud.UploadAsync(
                    state.CloudUrl,
                    _local.ReadToken(state),
                    new UploadRequest { SchemaVersion = _snapshots.SchemaVersion,
                        AppliedResetMarkId = state.AppliedResetMarkId, Changes = batch.Changes },
                    cancellationToken);

                // Only now, when the cloud has saved them, are the entries removed.
                await _local.CompleteBatchAsync(batch, answer.Rejected, cancellationToken);
            }

            await _local.RecordUploadErrorAsync(null, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            await _local.RecordUploadErrorAsync(ex.Message, cancellationToken);
            throw;
        }
    }
}
