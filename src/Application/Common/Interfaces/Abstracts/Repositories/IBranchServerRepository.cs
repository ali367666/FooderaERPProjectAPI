using Application.Sync.Dtos.Response;
using Domain.Entities.Sync;

namespace Application.Common.Interfaces.Abstracts.Repositories;

/// <summary>Cloud side: the restaurants' own servers and the ids given to them.</summary>
public interface IBranchServerRepository
{
    Task AddPairingCodeAsync(BranchPairingCode code, CancellationToken cancellationToken);

    /// <summary>Marks an unused, unexpired code as used and returns it; null when there is none.</summary>
    Task<BranchPairingCode?> TakePairingCodeAsync(string codeHash, DateTime utcNow, CancellationToken cancellationToken);

    Task AddServerAsync(BranchServer server, CancellationToken cancellationToken);
    Task DeactivateBranchServersAsync(int restaurantId, CancellationToken cancellationToken);
    Task<BranchServer?> GetByIdAsync(int id, CancellationToken cancellationToken);
    Task<BranchServer?> GetActiveByTokenHashAsync(string tokenHash, CancellationToken cancellationToken);
    Task<List<BranchServerResponse>> GetByCompanyAsync(int companyId, CancellationToken cancellationToken);

    /// <summary>Reserves id ranges for a server. <paramref name="tables"/> null means every table that needs them.</summary>
    Task<List<IdBlockResponse>> AllocateIdBlocksAsync(
        int branchServerId, IReadOnlyCollection<string>? tables, int perTable, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
