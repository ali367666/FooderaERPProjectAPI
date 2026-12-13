using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Sync.Dtos.Response;
using MediatR;

namespace Application.Sync.Queries.GetSyncStatus;

public class GetSyncStatusQueryHandler : IRequestHandler<GetSyncStatusQuery, SyncStatusResponse>
{
    private readonly ILocalSyncRepository _local;
    private readonly IDeploymentInfo _deployment;

    public GetSyncStatusQueryHandler(ILocalSyncRepository local, IDeploymentInfo deployment)
    {
        _local = local;
        _deployment = deployment;
    }

    public async Task<SyncStatusResponse> Handle(GetSyncStatusQuery request, CancellationToken cancellationToken)
    {
        var status = _deployment.IsLocal
            ? await _local.GetStatusAsync(cancellationToken)
            : new SyncStatusResponse();
        status.IsLocal = _deployment.IsLocal;
        return status;
    }
}
