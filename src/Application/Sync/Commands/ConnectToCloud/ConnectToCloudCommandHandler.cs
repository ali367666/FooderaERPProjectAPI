using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Sync.Commands.DownloadCloudData;
using Application.Sync.Dtos.Request;
using Application.Sync.Dtos.Response;
using MediatR;

namespace Application.Sync.Commands.ConnectToCloud;

public class ConnectToCloudCommandHandler : IRequestHandler<ConnectToCloudCommand, SyncStatusResponse>
{
    private readonly ILocalSyncRepository _local;
    private readonly ICloudSyncClient _cloud;
    private readonly ICurrentUserService _currentUser;
    private readonly IDeploymentInfo _deployment;
    private readonly IMediator _mediator;

    public ConnectToCloudCommandHandler(ILocalSyncRepository local, ICloudSyncClient cloud, ICurrentUserService currentUser, IDeploymentInfo deployment, IMediator mediator)
    {
        _local = local;
        _cloud = cloud;
        _currentUser = currentUser;
        _deployment = deployment;
        _mediator = mediator;
    }

    public async Task<SyncStatusResponse> Handle(ConnectToCloudCommand request, CancellationToken cancellationToken)
    {
        if (!_deployment.IsLocal)
            throw new BadRequestException("Yalnız restoranın öz serveri buluda qoşulur.");
        // Whoever connects the server decides where its data goes.
        // The installer may do it only while the server is still empty: once anyone has an account, an administrator must.
        if (!_currentUser.IsSuperAdmin
            && !(request.DuringInstallation && !await _local.HasUsersAsync(cancellationToken)))
            throw new BadRequestException("Serveri yalnız administrator qoşa bilər.");

        if (await _local.GetStateAsync(cancellationToken) is not null)
            throw new BadRequestException("Bu server artıq buluda qoşulub.");
        // Companies and orders made before pairing carry ids the cloud may already use.
        if (await _local.HasOwnDataAsync(cancellationToken))
            throw new BadRequestException("Bu serverdə artıq şirkət və ya satış məlumatı var. Buluda yalnız təmiz quraşdırma qoşula bilər.");

        var dto = request.Request;
        var cloudUrl = dto.CloudUrl.Trim().TrimEnd('/');
        var paired = await _cloud.PairAsync(
            cloudUrl, new PairServerRequest { Code = dto.Code, ServerName = dto.ServerName }, cancellationToken);

        await _local.SavePairingAsync(cloudUrl, paired, cancellationToken);

        // Menu and users right away. The pairing stands even if this fails: it is tried again in the background,
        // and the status shows why.
        try
        {
            await _mediator.Send(new DownloadCloudDataCommand(), cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
        }

        return await _local.GetStatusAsync(cancellationToken);
    }
}
