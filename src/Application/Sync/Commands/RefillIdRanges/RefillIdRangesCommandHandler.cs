using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using MediatR;

namespace Application.Sync.Commands.RefillIdRanges;

public class RefillIdRangesCommandHandler : IRequestHandler<RefillIdRangesCommand>
{
    private readonly ILocalSyncRepository _local;
    private readonly ICloudSyncClient _cloud;

    public RefillIdRangesCommandHandler(ILocalSyncRepository local, ICloudSyncClient cloud)
    {
        _local = local;
        _cloud = cloud;
    }

    public async Task Handle(RefillIdRangesCommand request, CancellationToken cancellationToken)
    {
        var state = await _local.GetStateAsync(cancellationToken);
        if (state is null)
            return;

        // First move to the spare blocks (needs no internet), then ask for new spares.
        var withoutSpare = await _local.UseSpareRangesAsync(cancellationToken);
        if (withoutSpare.Count == 0)
            return;

        var blocks = await _cloud.GetIdBlocksAsync(state.CloudUrl, _local.ReadToken(state), withoutSpare, cancellationToken);
        await _local.AddRangesAsync(blocks, cancellationToken);
    }
}
