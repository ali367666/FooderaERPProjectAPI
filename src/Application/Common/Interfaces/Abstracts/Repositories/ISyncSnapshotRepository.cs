using Application.Sync.Dtos.Response;

namespace Application.Common.Interfaces.Abstracts.Repositories;

/// <summary>Cloud side: a company's copy of the cloud-owned tables.</summary>
public interface ISyncSnapshotRepository
{
    /// <summary>The newest migration this program knows.</summary>
    string SchemaVersion { get; }

    Task<SnapshotResponse> ReadAsync(
        int companyId, int? branchId, IReadOnlyDictionary<string, string> knownHashes, CancellationToken cancellationToken);

    /// <summary>The company's newest data reset, 0 when it never had one.</summary>
    Task<int> LatestResetMarkIdAsync(int companyId, CancellationToken cancellationToken);

    /// <summary>Adds to a snapshot what the company's data resets ask of a server that has applied up to the given one.</summary>
    Task AddResetMarksAsync(SnapshotResponse snapshot, int appliedMarkId, CancellationToken cancellationToken);
}
