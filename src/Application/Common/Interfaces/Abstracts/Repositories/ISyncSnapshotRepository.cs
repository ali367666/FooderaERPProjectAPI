using Application.Sync.Dtos.Response;

namespace Application.Common.Interfaces.Abstracts.Repositories;

/// <summary>Cloud side: a company's copy of the cloud-owned tables.</summary>
public interface ISyncSnapshotRepository
{
    /// <summary>The newest migration this program knows.</summary>
    string SchemaVersion { get; }

    Task<SnapshotResponse> ReadAsync(
        int companyId, int? branchId, IReadOnlyDictionary<string, string> knownHashes, CancellationToken cancellationToken);
}
