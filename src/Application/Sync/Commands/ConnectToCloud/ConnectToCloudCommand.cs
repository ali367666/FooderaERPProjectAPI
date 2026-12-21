using Application.Sync.Dtos.Request;
using Application.Sync.Dtos.Response;
using MediatR;

namespace Application.Sync.Commands.ConnectToCloud;

public record ConnectToCloudCommand(ConnectToCloudRequest Request) : IRequest<SyncStatusResponse>;
