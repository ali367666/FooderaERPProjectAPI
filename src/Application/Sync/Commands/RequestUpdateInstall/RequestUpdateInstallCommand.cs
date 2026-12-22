using MediatR;

namespace Application.Sync.Commands.RequestUpdateInstall;

/// <summary>"Update now" on a restaurant's server.</summary>
public sealed record RequestUpdateInstallCommand(bool FromServerComputer) : IRequest;
