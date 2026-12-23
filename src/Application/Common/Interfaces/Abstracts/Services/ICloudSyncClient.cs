using Application.Sync.Dtos.Request;
using Application.Sync.Dtos.Response;

namespace Application.Common.Interfaces.Abstracts.Services;

/// <summary>Calls a restaurant's server makes to the cloud (always outwards; the cloud never calls a restaurant).</summary>
public interface ICloudSyncClient
{
    Task<PairServerResponse> PairAsync(string cloudUrl, PairServerRequest request, CancellationToken cancellationToken);

    Task<SnapshotResponse> GetSnapshotAsync(
        string cloudUrl, string token, SnapshotRequest request, CancellationToken cancellationToken);

    Task<BranchLicenseResponse> GetLicenseAsync(string cloudUrl, string token, CancellationToken cancellationToken);

    Task<ReleaseResponse> GetReleaseAsync(string cloudUrl, string token, CancellationToken cancellationToken);

    /// <summary>Hands the package to <paramref name="save"/> as it arrives, without holding it in memory.</summary>
    Task DownloadPackageAsync(
        string cloudUrl, string token, Func<Stream, Task> save, CancellationToken cancellationToken);

    Task SendSecurityAlertAsync(string cloudUrl, string token, SecurityAlertRequest request, CancellationToken cancellationToken);

    /// <summary>A change made in the restaurant's admin panel, done in the cloud in that person's name.</summary>
    Task<ForwardedResponse> ForwardAsync(
        string cloudUrl, string token, ForwardedRequest request, CancellationToken cancellationToken);

    Task<UploadResponse> UploadAsync(
        string cloudUrl, string token, UploadRequest request, CancellationToken cancellationToken);

    Task<List<IdBlockResponse>> GetIdBlocksAsync(
        string cloudUrl, string token, IReadOnlyCollection<string> tables, CancellationToken cancellationToken);
}
