using System.Text.Json;
using Application.Common.Caching;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Sync.Dtos;
using Application.Sync.Dtos.Request;
using Application.Sync.Dtos.Response;
using Domain.Entities.Sync;
using Infrastructure.Persistence.Context;
using Infrastructure.Sync;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

using Infrastructure.Services;

namespace Infrastructure.Persistence.Repositories;

public class LocalSyncRepository : ILocalSyncRepository
{
    private const string CaptureFunction = """
        CREATE OR REPLACE FUNCTION foodera_sync_capture() RETURNS trigger LANGUAGE plpgsql AS $$
        DECLARE
            changed integer;
            offline boolean := current_setting('foodera.offline_edit', true) IS NOT DISTINCT FROM 'on';
        BEGIN
            -- Rows being received from the cloud must not be sent back to it.
            IF current_setting('foodera.sync_apply', true) = 'on' THEN
                RETURN NULL;
            END IF;
            -- A table with the argument is the cloud's: only what is changed here without the cloud goes up.
            IF TG_NARGS > 0 AND TG_ARGV[0] = 'edits-only' AND NOT offline THEN
                RETURN NULL;
            END IF;
            -- A table without a number of its own is noted by the column it hangs on.
            IF TG_OP = 'DELETE' THEN
                changed := (to_jsonb(OLD) ->> CASE WHEN TG_NARGS > 1 THEN TG_ARGV[1] ELSE 'Id' END)::integer;
            ELSE
                changed := (to_jsonb(NEW) ->> CASE WHEN TG_NARGS > 1 THEN TG_ARGV[1] ELSE 'Id' END)::integer;
            END IF;
            INSERT INTO "SyncOutboxEntries" ("TableName", "RowId", "Operation", "ChangedAtUtc")
            -- A small letter marks an offline change.
            VALUES (TG_TABLE_NAME, changed, CASE WHEN offline THEN lower(left(TG_OP, 1)) ELSE left(TG_OP, 1) END, now());
            RETURN NULL;
        END $$;
        """;

    private readonly AppDbContext _context;
    private readonly IDataProtector _protector;
    private readonly IDataProtector _staffKeyProtector;
    private readonly IQueryCache _cache;

    public LocalSyncRepository(AppDbContext context, IDataProtectionProvider protection, IQueryCache cache)
    {
        _cache = cache;
        _context = context;
        _protector = protection.CreateProtector("Sync.ServerToken.v1");
        _staffKeyProtector = protection.CreateProtector(StaffSecretHasher.PairedKeyPurpose);
    }

    public Task<SyncState?> GetStateAsync(CancellationToken cancellationToken) =>
        _context.SyncStates.AsNoTracking().FirstOrDefaultAsync(cancellationToken);

    public async Task SetMenuItemPrintersAsync(
        int menuItemId, int companyId, int? printerId, int? setPrinterId, CancellationToken cancellationToken)
    {
        await _context.MenuItems.IgnoreQueryFilters()
            .Where(x => x.Id == menuItemId && x.CompanyId == companyId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(x => x.PrinterId, printerId).SetProperty(x => x.SetPrinterId, setPrinterId),
                cancellationToken);
        await _cache.InvalidateAsync(companyId, new[] { CacheTag.CompanyWide }, CancellationToken.None);
    }

    public string ReadToken(SyncState state) => _protector.Unprotect(state.ProtectedToken);

    public async Task<bool> HasOwnDataAsync(CancellationToken cancellationToken) =>
        await _context.Orders.AnyAsync(cancellationToken)
        || await _context.Companies.AnyAsync(x => x.CompanyCode != Domain.Constants.PlatformCompany.Code, cancellationToken);

    public Task<bool> HasUsersAsync(CancellationToken cancellationToken) =>
        _context.Users.IgnoreQueryFilters().AnyAsync(cancellationToken);

    public Dictionary<string, string> ReadHashes(SyncState state) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(state.TableHashes) ?? new();

    private static bool IsEdit(string operation) => operation is "i" or "u" or "d";

    public async Task ApplyResetAsync(SnapshotResponse snapshot, CancellationToken cancellationToken)
    {
        _context.ChangeTracker.Clear();
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        await _context.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(724001)", cancellationToken);
        var state = await _context.SyncStates.FirstAsync(cancellationToken);
        if (snapshot.CompanyId != state.CloudCompanyId)
            throw new InvalidOperationException("The cloud sent another company's data.");
        var company = state.CloudCompanyId;

        // What is removed here is already gone in the cloud: it must not be sent there as a change.
        await _context.Database.ExecuteSqlRawAsync("SET LOCAL foodera.sync_apply = 'on'", cancellationToken);
        await new global::Persistence.Repositories.CompanyDataResetRepository(_context)
            .ClearOperationsAsync(company, cancellationToken);

        var devices = new[] { "Printers", "ScaleDevices", "FiscalDevices", "Workstations" };
        var cleared = SyncTableCatalog.BranchOwned.Except(devices).Except(new[] { "AuditLogs" }).Append("StockItems").ToList();
        if (snapshot.ResetCatalogs || snapshot.ResetFull)
        {
            // Rows the restaurant added itself would otherwise survive the download.
            await _context.Counterparties.IgnoreQueryFilters().Where(x => x.CompanyId == company)
                .ExecuteDeleteAsync(cancellationToken);
            cleared.Add("Counterparties");
            // Offline changes of what is gone.
            cleared.AddRange(SyncTableCatalog.HeldWhileEditsWait);
        }

        if (snapshot.ResetFull)
        {
            await _context.RestaurantTables.IgnoreQueryFilters().Where(x => x.CompanyId == company)
                .ExecuteDeleteAsync(cancellationToken);
            await _context.Printers.IgnoreQueryFilters().Where(x => x.CompanyId == company).ExecuteDeleteAsync(cancellationToken);
            await _context.ScaleDevices.IgnoreQueryFilters().Where(x => x.CompanyId == company).ExecuteDeleteAsync(cancellationToken);
            await _context.FiscalDevices.IgnoreQueryFilters().Where(x => x.CompanyId == company).ExecuteDeleteAsync(cancellationToken);
            await _context.Workstations.IgnoreQueryFilters().Where(x => x.CompanyId == company).ExecuteDeleteAsync(cancellationToken);
            cleared.AddRange(devices);
            cleared.Add("RestaurantTables");
        }

        await _context.SyncOutboxEntries.Where(x => cleared.Contains(x.TableName)).ExecuteDeleteAsync(cancellationToken);

        state.AppliedResetMarkId = snapshot.ResetMarkId;
        state.TableHashes = "{}";
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await _cache.InvalidateAsync(company, new[] { CacheTag.CompanyWide }, CancellationToken.None);
    }

    public async Task ApplySnapshotAsync(SnapshotResponse snapshot, CancellationToken cancellationToken)
    {
        _context.ChangeTracker.Clear();
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        // One download at a time (the background one and a manual one may meet).
        await _context.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(724001)", cancellationToken);
        var state = await _context.SyncStates.FirstAsync(cancellationToken);
        if (snapshot.CompanyId != state.CloudCompanyId)
            throw new InvalidOperationException("The cloud sent another company's data.");

        // Offline changes still waiting to go up are not overwritten; those tables come again next time.
        var offlineTables = SyncTableCatalog.HeldWhileEditsWait.ToList();
        var waiting = await _context.SyncOutboxEntries.AnyAsync(
            x => x.Error == null && (x.Operation == "i" || x.Operation == "u" || x.Operation == "d")
                 && offlineTables.Contains(x.TableName), cancellationToken);
        if (waiting)
            snapshot.Tables.RemoveAll(t => offlineTables.Contains(t.Table));

        if (snapshot.Tables.Count > 0 || snapshot.BranchTables.Count > 0)
        {
            // Rows arrive as one consistent set, so links and triggers are not checked row by row. Needs the
            // database owner, which a restaurant's installation is.
            await _context.Database.ExecuteSqlRawAsync(
                "SET LOCAL session_replication_role = replica", cancellationToken);
            await SnapshotWriter.WriteAsync(_context, snapshot, cancellationToken);
        }

        var hashes = ReadHashes(state);
        foreach (var table in snapshot.Tables)
            hashes[table.Table] = table.Hash;
        state.TableHashes = JsonSerializer.Serialize(hashes);
        state.LastDownloadAtUtc = DateTime.UtcNow;
        state.LastDownloadError = null;
        state.AppliedResetMarkId = snapshot.ResetMarkId;

        // The setting above must not apply to our own bookkeeping.
        await _context.Database.ExecuteSqlRawAsync("SET LOCAL session_replication_role = DEFAULT", cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        // The rows were written past the change tracker: every cached answer of the company is now doubtful.
        if (snapshot.Tables.Count > 0)
            await _cache.InvalidateAsync(snapshot.CompanyId, new[] { CacheTag.CompanyWide }, CancellationToken.None);
    }

    public async Task RecordDownloadErrorAsync(string error, CancellationToken cancellationToken)
    {
        _context.ChangeTracker.Clear();
        var text = error.Length > 500 ? error[..500] : error;
        await _context.SyncStates.ExecuteUpdateAsync(
            s => s.SetProperty(x => x.LastDownloadError, text), cancellationToken);
    }

    public async Task<List<string>> GetFileAddressesAsync(CancellationToken cancellationToken)
    {
        var addresses = new List<string>();
        foreach (var name in SyncTableCatalog.Downloaded)
        {
            var table = SyncTable.Of(_context, name);
            foreach (var column in table.Columns.Where(c => c.EndsWith("Url", StringComparison.Ordinal)))
            {
#pragma warning disable EF1002 // names from the EF model
                addresses.AddRange(await _context.Database
                    .SqlQueryRaw<string>($"SELECT DISTINCT \"{column}\" AS \"Value\" FROM \"{name}\" WHERE \"{column}\" LIKE 'http%'")
                    .ToListAsync(cancellationToken));
#pragma warning restore EF1002
            }
        }

        return addresses;
    }

    public async Task SavePairingAsync(string cloudUrl, PairServerResponse paired, CancellationToken cancellationToken)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        _context.SyncStates.Add(new SyncState
        {
            CloudUrl = cloudUrl,
            ProtectedToken = _protector.Protect(paired.Token),
            ProtectedStaffKey = paired.StaffKey is null ? null : _staffKeyProtector.Protect(paired.StaffKey),
            BranchServerId = paired.BranchServerId,
            CloudCompanyId = paired.CompanyId,
            CloudRestaurantId = paired.RestaurantId,
            PairedAtUtc = DateTime.UtcNow
        });
        await AddRangesAsync(paired.IdBlocks, cancellationToken);

        // Move every counter into the first block of its table.
        var ranges = await _context.SyncIdRanges.ToListAsync(cancellationToken);
        foreach (var first in ranges.GroupBy(x => x.TableName).Select(g => g.MinBy(x => x.FirstId)!))
            await ApplyAsync(first, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        await InstallChangeCaptureAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<SyncStatusResponse> GetStatusAsync(CancellationToken cancellationToken)
    {
        var state = await GetStateAsync(cancellationToken);
        return new SyncStatusResponse
        {
            IsLocal = true,
            IsConnected = state is not null,
            CloudUrl = state?.CloudUrl,
            RestaurantId = state?.CloudRestaurantId,
            PairedAtUtc = state?.PairedAtUtc,
            LastDownloadAtUtc = state?.LastDownloadAtUtc,
            LastDownloadError = state?.LastDownloadError,
            PendingChanges = state is null ? 0 : await _context.SyncOutboxEntries.CountAsync(cancellationToken),
            FailedChanges = state is null ? 0 : await _context.SyncOutboxEntries.CountAsync(x => x.Error != null, cancellationToken),
            LastUploadError = state?.LastUploadError
        };
    }

    public async Task<List<string>> UseSpareRangesAsync(CancellationToken cancellationToken)
    {
        var ranges = await _context.SyncIdRanges.OrderBy(x => x.FirstId).ToListAsync(cancellationToken);
        var withoutSpare = new List<string>();

        foreach (var table in SyncTableCatalog.NeedingIdBlocks)
        {
            var own = ranges.Where(x => x.TableName == table).ToList();
            var current = own.Where(x => x.AppliedAtUtc != null).MaxBy(x => x.AppliedAtUtc);
            var spare = own.FirstOrDefault(x => x.AppliedAtUtc == null);

            // Switch when less than a fifth of the block is left.
            var nearlyUsedUp = current is null
                || current.LastId - await LastUsedIdAsync(table, cancellationToken) <= (current.LastId - current.FirstId) / 5;
            if (nearlyUsedUp && spare is not null)
            {
                await ApplyAsync(spare, cancellationToken);
                await _context.SaveChangesAsync(cancellationToken);
                spare = own.FirstOrDefault(x => x.AppliedAtUtc == null);
            }

            if (spare is null)
                withoutSpare.Add(table);
        }

        return withoutSpare;
    }

    public async Task AddRangesAsync(IReadOnlyCollection<IdBlockResponse> blocks, CancellationToken cancellationToken)
    {
        // Table names become part of SQL: take only the ones of our own list.
        foreach (var block in blocks.Where(b => SyncTableCatalog.NeedingIdBlocks.Contains(b.Table)))
        {
            if (block.FirstId <= 0 || block.LastId < block.FirstId)
                continue;
            _context.SyncIdRanges.Add(new SyncIdRange { TableName = block.Table, FirstId = block.FirstId, LastId = block.LastId });
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<OutboxBatch> ReadBatchAsync(int size, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var batch = new OutboxBatch();

        // One picture of the database, so a row and the rows it belongs to are read as they were together.
        await using var transaction =
            await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, cancellationToken);

        var entries = await _context.SyncOutboxEntries
            .AsNoTracking()
            .Where(x => x.RetryAtUtc == null || x.RetryAtUtc <= now)
            .OrderBy(x => x.Id)
            .Take(size)
            .ToListAsync(cancellationToken);
        batch.EntryIds = entries.Select(x => x.Id).ToList();

        var sendable = entries.Where(x => SyncTableCatalog.NeedingIdBlocks.Contains(x.TableName)
                                          || SyncTableCatalog.ReportedColumns.ContainsKey(x.TableName)
                                          || SyncTableCatalog.OfflineLinks.ContainsKey(x.TableName));
        foreach (var group in sendable.GroupBy(x => x.TableName))
        {
            if (SyncTableCatalog.OfflineLinks.TryGetValue(group.Key, out var parent))
            {
                foreach (var id in group.Select(x => x.RowId).Distinct())
                {
#pragma warning disable EF1002 // names of our own list and a number
                    var links = await _context.Database
                        .SqlQueryRaw<string>(
                            $"SELECT COALESCE(jsonb_agg(to_jsonb(t)), '[]')::text AS \"Value\" FROM \"{group.Key}\" t WHERE t.\"{parent}\" = {id}")
                        .ToListAsync(cancellationToken);
#pragma warning restore EF1002
                    batch.Changes.Add(new UploadChange { Table = group.Key, Id = id, Row = links[0], Edit = true });
                }
                continue;
            }

            var table = SyncTable.Of(_context, group.Key);
            var ids = group.Select(x => x.RowId).Distinct().ToList();

#pragma warning disable EF1002 // a table name of our own list and numbers
            var rows = await _context.Database
                .SqlQueryRaw<string>(
                    $"SELECT to_jsonb(t)::text AS \"Value\" FROM \"{table.Name}\" t WHERE t.\"Id\" IN ({string.Join(",", ids)})")
                .ToListAsync(cancellationToken);
#pragma warning restore EF1002

            var byId = rows.ToDictionary(r => JsonDocument.Parse(r).RootElement.GetProperty("Id").GetInt32());
            var edited = SyncTableCatalog.OfflineEditable.Contains(table.Name)
                ? group.Where(x => IsEdit(x.Operation)).Select(x => x.RowId).ToHashSet()
                : new HashSet<int>();
            batch.Changes.AddRange(ids.Select(id => new UploadChange
            {
                Edit = edited.Contains(id),
                Table = table.Name,
                Id = id,
                Row = byId.GetValueOrDefault(id)
            }));
        }

        await transaction.CommitAsync(cancellationToken);
        return batch;
    }

    public async Task CompleteBatchAsync(
        OutboxBatch batch, IReadOnlyCollection<RejectedChange> rejected, CancellationToken cancellationToken)
    {
        _context.ChangeTracker.Clear();
        var refused = rejected.ToDictionary(x => (x.Table, x.Id), x => x.Reason);
        var retryAt = DateTime.UtcNow.AddMinutes(10);

        var entries = await _context.SyncOutboxEntries
            .Where(x => batch.EntryIds.Contains(x.Id))
            .ToListAsync(cancellationToken);

        foreach (var entry in entries)
        {
            if (refused.TryGetValue((entry.TableName, entry.RowId), out var reason))
            {
                entry.Error = reason.Length > 500 ? reason[..500] : reason;
                entry.RetryAtUtc = retryAt;
            }
            else
            {
                _context.SyncOutboxEntries.Remove(entry);
            }
        }

        // The cloud refused an offline change of the menu or a hall: its own version is to come back.
        if (batch.Changes.Any(c => c.Edit && refused.ContainsKey((c.Table, c.Id))))
            (await _context.SyncStates.FirstAsync(cancellationToken)).TableHashes = "{}";

        // A row that has now gone through also settles what was refused for it before.
        var sent = batch.Changes.Where(c => !refused.ContainsKey((c.Table, c.Id))).ToList();
        foreach (var group in sent.GroupBy(c => c.Table))
        {
            var ids = group.Select(c => c.Id).ToList();
            var older = await _context.SyncOutboxEntries
                .Where(x => x.TableName == group.Key && x.Error != null && ids.Contains(x.RowId) && !batch.EntryIds.Contains(x.Id))
                .ToListAsync(cancellationToken);
            _context.SyncOutboxEntries.RemoveRange(older);
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordUploadErrorAsync(string? error, CancellationToken cancellationToken)
    {
        _context.ChangeTracker.Clear();
        var text = error is { Length: > 500 } ? error[..500] : error;
        await _context.SyncStates.ExecuteUpdateAsync(
            s => s.SetProperty(x => x.LastUploadError, text), cancellationToken);
    }

    public async Task InstallChangeCaptureAsync(CancellationToken cancellationToken)
    {
        await _context.Database.ExecuteSqlRawAsync(CaptureFunction, cancellationToken);
        foreach (var table in SyncTableCatalog.NeedingIdBlocks.Concat(SyncTableCatalog.OfflineLinks.Keys))
        {
            var argument = SyncTableCatalog.OfflineLinks.TryGetValue(table, out var parent) ? $"'edits-only', '{parent}'"
                : SyncTableCatalog.BranchOwned.Contains(table) || SyncTableCatalog.Shared.Contains(table) ? ""
                : "'edits-only'";
#pragma warning disable EF1002 // names from SyncTableCatalog
            await _context.Database.ExecuteSqlRawAsync(
                $"CREATE OR REPLACE TRIGGER foodera_sync AFTER INSERT OR UPDATE OR DELETE ON \"{table}\" " +
                $"FOR EACH ROW EXECUTE FUNCTION foodera_sync_capture({argument})", cancellationToken);
#pragma warning restore EF1002
        }

        foreach (var (table, columns) in SyncTableCatalog.ReportedColumns)
        {
#pragma warning disable EF1002 // names from SyncTableCatalog
            await _context.Database.ExecuteSqlRawAsync(
                $"CREATE OR REPLACE TRIGGER foodera_sync_reported AFTER UPDATE OF {SyncTable.Quote(columns)} ON \"{table}\" " +
                "FOR EACH ROW EXECUTE FUNCTION foodera_sync_capture()", cancellationToken);
#pragma warning restore EF1002
        }
    }

    private async Task ApplyAsync(SyncIdRange range, CancellationToken cancellationToken)
    {
        // Integers from our own database and a table name from SyncTableCatalog: nothing here is free text.
#pragma warning disable EF1002
        // Rows made here before the pairing may already sit inside the block: count on from the last of them.
        var used = (await _context.Database.SqlQueryRaw<int>(
                $"SELECT COALESCE(MAX(\"Id\"), 0) AS \"Value\" FROM \"{range.TableName}\" " +
                $"WHERE \"Id\" BETWEEN {range.FirstId} AND {range.LastId}")
            .ToListAsync(cancellationToken))[0];
        var next = Math.Max(range.FirstId, used + 1);
        // A block that is already full leaves the counter at its end; the next round moves on to the spare.
        var restart = next > range.LastId
            ? $"RESTART {range.LastId}'; PERFORM nextval(pg_get_serial_sequence('public.\"{range.TableName}\"', 'Id'))"
            : $"RESTART {next}'";

        await _context.Database.ExecuteSqlRawAsync(
            $"DO $$ BEGIN EXECUTE 'ALTER SEQUENCE ' || pg_get_serial_sequence('public.\"{range.TableName}\"', 'Id') || " +
            $"' MINVALUE {range.FirstId} MAXVALUE {range.LastId} START {range.FirstId} {restart}; END $$",
            cancellationToken);
#pragma warning restore EF1002
        range.AppliedAtUtc = DateTime.UtcNow;
    }

    private async Task<long> LastUsedIdAsync(string table, CancellationToken cancellationToken)
    {
#pragma warning disable EF1002
        var values = await _context.Database.SqlQueryRaw<long>(
                $"SELECT COALESCE(pg_sequence_last_value(pg_get_serial_sequence('public.\"{table}\"', 'Id')::regclass), 0) AS \"Value\"")
            .ToListAsync(cancellationToken);
#pragma warning restore EF1002
        return values[0];
    }
}
