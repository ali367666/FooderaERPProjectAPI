using MediatR;

namespace Application.Sync.Commands.UploadChanges;

/// <summary>Restaurant's server: sends the waiting changes to the cloud.</summary>
public record UploadChangesCommand : IRequest;
