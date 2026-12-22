using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Sync.Dtos.Response;
using MediatR;

namespace Application.Sync.Queries.GetUpdateStatus;

public class GetUpdateStatusQueryHandler : IRequestHandler<GetUpdateStatusQuery, UpdateStatusResponse>
{
    private readonly IDeploymentInfo _deployment;
    private readonly IUpdateInbox _inbox;

    public GetUpdateStatusQueryHandler(IDeploymentInfo deployment, IUpdateInbox inbox)
    {
        _deployment = deployment;
        _inbox = inbox;
    }

    public Task<UpdateStatusResponse> Handle(GetUpdateStatusQuery request, CancellationToken cancellationToken)
    {
        if (!_deployment.IsLocal || !_inbox.IsEnabled)
            return Task.FromResult(new UpdateStatusResponse());

        var status = _inbox.ReadStatus();
        status.CanInstallHere = request.FromServerComputer;
        return Task.FromResult(status);
    }
}
