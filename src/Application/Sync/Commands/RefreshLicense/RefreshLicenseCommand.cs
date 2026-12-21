using MediatR;

namespace Application.Sync.Commands.RefreshLicense;

/// <summary>Restaurant's server: takes over a payment made in the cloud, so no key has to be typed in.</summary>
public record RefreshLicenseCommand : IRequest;
