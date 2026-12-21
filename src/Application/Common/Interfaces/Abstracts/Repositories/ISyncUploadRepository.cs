using Application.Sync.Dtos.Request;
using Application.Sync.Dtos.Response;
using Domain.Entities.Sync;

namespace Application.Common.Interfaces.Abstracts.Repositories;

/// <summary>Cloud side: saving what a restaurant's server sends.</summary>
public interface ISyncUploadRepository
{
    /// <summary>Saves every change that belongs to the server's branch; returns the ones refused and why.</summary>
    Task<List<RejectedChange>> ApplyAsync(
        BranchServer server, IReadOnlyList<UploadChange> changes, CancellationToken cancellationToken);
}
