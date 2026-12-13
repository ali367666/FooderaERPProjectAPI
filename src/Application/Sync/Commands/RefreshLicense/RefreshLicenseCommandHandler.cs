using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.License;
using MediatR;

namespace Application.Sync.Commands.RefreshLicense;

public class RefreshLicenseCommandHandler : IRequestHandler<RefreshLicenseCommand>
{
    private readonly ILocalSyncRepository _local;
    private readonly ICloudSyncClient _cloud;
    private readonly ILicenseRepository _licenses;
    private readonly ILicenseKeyService _keys;
    private readonly IMediator _mediator;

    public RefreshLicenseCommandHandler(
        ILocalSyncRepository local,
        ICloudSyncClient cloud,
        ILicenseRepository licenses,
        ILicenseKeyService keys,
        IMediator mediator)
    {
        _local = local;
        _cloud = cloud;
        _licenses = licenses;
        _keys = keys;
        _mediator = mediator;
    }

    public async Task Handle(RefreshLicenseCommand request, CancellationToken cancellationToken)
    {
        var state = await _local.GetStateAsync(cancellationToken);
        if (state is null)
            return;

        var key = (await _cloud.GetLicenseAsync(state.CloudUrl, _local.ReadToken(state), cancellationToken)).LicenseKey;
        // Signed by the platform, like a key typed in by hand.
        if (key is null || _keys.Verify(key) is not { } payload || payload.ExpiresAtUtc <= DateTime.UtcNow)
            return;

        var license = await _licenses.GetByCompanyIdAsync(state.CloudCompanyId, cancellationToken);
        if (license?.LicenseKeyExpiresAtUtc is { } current && current >= payload.ExpiresAtUtc)
            return;

        await _mediator.Send(
            new ImportLicenseKeyCommand(new ImportLicenseKeyRequest { LicenseKey = key }), cancellationToken);
    }
}
