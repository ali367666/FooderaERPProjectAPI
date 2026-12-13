namespace Application.Common.Interfaces.Abstracts.Services;

/// <summary>Restaurant's server: keeps its own copy of the pictures kept in the cloud.</summary>
public interface ICloudFileMirror
{
    Task DownloadMissingAsync(IReadOnlyCollection<string> addresses, CancellationToken cancellationToken);
}
