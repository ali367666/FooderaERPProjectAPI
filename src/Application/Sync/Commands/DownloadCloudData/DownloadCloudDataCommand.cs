using MediatR;

namespace Application.Sync.Commands.DownloadCloudData;

/// <summary>Restaurant's server: brings menu, users, tables and settings up to date with the cloud.</summary>
public record DownloadCloudDataCommand : IRequest;
