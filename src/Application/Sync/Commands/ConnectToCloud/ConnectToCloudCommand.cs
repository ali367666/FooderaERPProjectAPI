using Application.Sync.Dtos.Request;
using Application.Sync.Dtos.Response;
using MediatR;

namespace Application.Sync.Commands.ConnectToCloud;

/// <param name="DuringInstallation">Sent by the installer on the server computer, when nobody has an account yet.</param>
public record ConnectToCloudCommand(ConnectToCloudRequest Request, bool DuringInstallation = false) : IRequest<SyncStatusResponse>;
