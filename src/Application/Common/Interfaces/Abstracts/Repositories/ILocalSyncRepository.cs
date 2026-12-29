using Application.Sync.Dtos;
using Application.Sync.Dtos.Response;
using Domain.Entities.Sync;

namespace Application.Common.Interfaces.Abstracts.Repositories;

/// <summary>Restaurant's server side: the pairing, the id ranges and the change capture.</summary>
public interface ILocalSyncRepository
{
    /// <summary>Which printers a dish goes to is the restaurant's own setting: a download does not bring it.</summary>
    Task SetMenuItemPrintersAsync(
        int menuItemId, int companyId, int? printerId, int? setPrinterId, CancellationToken cancellationToken);

    Task<SyncState?> GetStateAsync(CancellationToken cancellationToken);
    string ReadToken(SyncState state);
    /// <summary>True when the installation already has a company of its own or orders.</summary>
    Task<bool> HasOwnDataAsync(CancellationToken cancellationToken);

    /// <summary>Whether anybody can sign in on this server yet.</summary>
    Task<bool> HasUsersAsync(CancellationToken cancellationToken);

    Dictionary<string, string> ReadHashes(SyncState state);

    /// <summary>Removes what this server recorded before the company's data was reset in the cloud.</summary>
    Task ApplyResetAsync(SnapshotResponse snapshot, CancellationToken cancellationToken);

    /// <summary>Makes the cloud-owned tables equal to what came from the cloud, in one transaction.</summary>
    Task ApplySnapshotAsync(SnapshotResponse snapshot, CancellationToken cancellationToken);

    Task RecordDownloadErrorAsync(string error, CancellationToken cancellationToken);

    /// <summary>Addresses of the pictures the downloaded rows point at.</summary>
    Task<List<string>> GetFileAddressesAsync(CancellationToken cancellationToken);

    /// <summary>Saves the pairing, moves the tables' counters into their blocks and starts capturing changes.</summary>
    Task SavePairingAsync(string cloudUrl, PairServerResponse paired, CancellationToken cancellationToken);

    Task<SyncStatusResponse> GetStatusAsync(CancellationToken cancellationToken);

    /// <summary>Switches nearly used up tables to their spare block; returns the tables that have no spare.</summary>
    Task<List<string>> UseSpareRangesAsync(CancellationToken cancellationToken);

    Task AddRangesAsync(IReadOnlyCollection<IdBlockResponse> blocks, CancellationToken cancellationToken);

    /// <summary>The oldest waiting changes, each row once and as it is now.</summary>
    Task<OutboxBatch> ReadBatchAsync(int size, CancellationToken cancellationToken);

    /// <summary>Removes the sent entries; refused ones are kept with the reason and tried again later.</summary>
    Task CompleteBatchAsync(
        OutboxBatch batch, IReadOnlyCollection<RejectedChange> rejected, CancellationToken cancellationToken);

    Task RecordUploadErrorAsync(string? error, CancellationToken cancellationToken);

    /// <summary>(Re)creates the triggers that write every change into the outbox.</summary>
    Task InstallChangeCaptureAsync(CancellationToken cancellationToken);
}
