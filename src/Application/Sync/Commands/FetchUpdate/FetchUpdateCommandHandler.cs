using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using MediatR;

namespace Application.Sync.Commands.FetchUpdate;

public class FetchUpdateCommandHandler : IRequestHandler<FetchUpdateCommand>
{
    private readonly ILocalSyncRepository _local;
    private readonly ICloudSyncClient _cloud;
    private readonly IUpdateInbox _inbox;

    public FetchUpdateCommandHandler(ILocalSyncRepository local, ICloudSyncClient cloud, IUpdateInbox inbox)
    {
        _local = local;
        _cloud = cloud;
        _inbox = inbox;
    }

    public async Task Handle(FetchUpdateCommand request, CancellationToken cancellationToken)
    {
        if (!_inbox.IsEnabled)
            return;
        var state = await _local.GetStateAsync(cancellationToken);
        if (state is null)
            return;

        var token = _local.ReadToken(state);
        var release = await _cloud.GetReleaseAsync(state.CloudUrl, token, cancellationToken);
        if (!_inbox.Wants(release))
            return;

        await _cloud.DownloadPackageAsync(
            state.CloudUrl, token, package => _inbox.SaveAsync(release, package, cancellationToken), cancellationToken);
    }
}
