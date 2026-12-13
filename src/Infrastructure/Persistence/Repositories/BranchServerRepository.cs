using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Sync.Dtos.Response;
using Domain.Entities.Sync;
using Infrastructure.Persistence.Context;
using Infrastructure.Sync;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Infrastructure.Persistence.Repositories;

public class BranchServerRepository : IBranchServerRepository
{
    private readonly AppDbContext _context;
    private readonly SyncOptions _options;

    public BranchServerRepository(AppDbContext context, IOptions<SyncOptions> options)
    {
        _context = context;
        _options = options.Value;
    }

    public async Task AddPairingCodeAsync(BranchPairingCode code, CancellationToken cancellationToken) =>
        await _context.BranchPairingCodes.AddAsync(code, cancellationToken);

    public async Task<BranchPairingCode?> TakePairingCodeAsync(
        string codeHash, DateTime utcNow, CancellationToken cancellationToken)
    {
        var taken = await _context.BranchPairingCodes
            .Where(x => x.CodeHash == codeHash && x.UsedAtUtc == null && x.ExpiresAtUtc > utcNow)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.UsedAtUtc, utcNow), cancellationToken);
        if (taken != 1)
            return null;

        return await _context.BranchPairingCodes
            .Include(x => x.Restaurant)
            .Where(x => x.CodeHash == codeHash)
            .OrderByDescending(x => x.UsedAtUtc)
            .FirstAsync(cancellationToken);
    }

    public async Task AddServerAsync(BranchServer server, CancellationToken cancellationToken) =>
        await _context.BranchServers.AddAsync(server, cancellationToken);

    public Task DeactivateBranchServersAsync(int restaurantId, CancellationToken cancellationToken) =>
        _context.BranchServers
            .Where(x => x.RestaurantId == restaurantId && x.IsActive)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsActive, false), cancellationToken);

    public Task<BranchServer?> GetByIdAsync(int id, CancellationToken cancellationToken) =>
        _context.BranchServers.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<BranchServer?> GetActiveByTokenHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        _context.BranchServers.FirstOrDefaultAsync(x => x.TokenHash == tokenHash && x.IsActive, cancellationToken);

    public Task<List<BranchServerResponse>> GetByCompanyAsync(int companyId, CancellationToken cancellationToken) =>
        _context.BranchServers
            .AsNoTracking()
            .Where(x => x.CompanyId == companyId)
            .OrderByDescending(x => x.IsActive)
            .ThenByDescending(x => x.CreatedAtUtc)
            .Select(x => new BranchServerResponse
            {
                Id = x.Id,
                RestaurantId = x.RestaurantId,
                RestaurantName = x.Restaurant.Name,
                Name = x.Name,
                IsActive = x.IsActive,
                CreatedAtUtc = x.CreatedAtUtc,
                LastSeenAtUtc = x.LastSeenAtUtc
            })
            .ToListAsync(cancellationToken);

    public async Task<List<IdBlockResponse>> AllocateIdBlocksAsync(
        int branchServerId, IReadOnlyCollection<string>? tables, int perTable, CancellationToken cancellationToken)
    {
        // Only names of our own list ever reach SQL, whatever the caller sent.
        var wanted = tables is null
            ? SyncTableCatalog.NeedingIdBlocks
            : SyncTableCatalog.NeedingIdBlocks.Where(tables.Contains).ToList();

        var blocks = new List<IdBlockResponse>();
        foreach (var table in wanted)
        {
            for (var i = 0; i < perTable; i++)
                blocks.Add(await ReserveAsync(branchServerId, table, cancellationToken));
        }

        return blocks;
    }

    // One short transaction per table: holding several table locks at once could deadlock with sales being written.
    private async Task<IdBlockResponse> ReserveAsync(int branchServerId, string table, CancellationToken cancellationToken)
    {
        var size = Math.Max(1, _options.IdBlockSize);
        var sequence = $"pg_get_serial_sequence('public.\"{table}\"', 'Id')";
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

#pragma warning disable EF1002 // table names come from SyncTableCatalog, the rest are numbers
        // Waits for inserts in progress and holds new ones back, so none can take an id of the range meanwhile.
        await _context.Database.ExecuteSqlRawAsync($"LOCK TABLE \"{table}\" IN SHARE ROW EXCLUSIVE MODE", cancellationToken);

        // nextval gives the first free id; setval then jumps the counter past the whole block.
        var first = (await _context.Database
            .SqlQueryRaw<long>($"SELECT nextval({sequence}) AS \"Value\"")
            .ToListAsync(cancellationToken))[0];
        var last = first + size - 1;
        if (last > int.MaxValue)
            throw new InvalidOperationException($"No ids left for the table {table}.");

        await _context.Database
            .SqlQueryRaw<long>($"SELECT setval({sequence}, {last}) AS \"Value\"")
            .ToListAsync(cancellationToken);
#pragma warning restore EF1002

        var block = new SyncIdBlock
        {
            BranchServerId = branchServerId,
            TableName = table,
            FirstId = (int)first,
            LastId = (int)last,
            CreatedAtUtc = DateTime.UtcNow
        };
        _context.SyncIdBlocks.Add(block);
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new IdBlockResponse { Table = table, FirstId = block.FirstId, LastId = block.LastId };
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => _context.SaveChangesAsync(cancellationToken);
}
