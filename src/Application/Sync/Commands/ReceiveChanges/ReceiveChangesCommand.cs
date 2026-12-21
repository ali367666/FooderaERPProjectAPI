using Application.Sync.Dtos.Request;
using Application.Sync.Dtos.Response;
using MediatR;

namespace Application.Sync.Commands.ReceiveChanges;

/// <summary>Cloud: saves what a restaurant's server sends.</summary>
public record ReceiveChangesCommand(string Token, UploadRequest Request) : IRequest<UploadResponse>;
