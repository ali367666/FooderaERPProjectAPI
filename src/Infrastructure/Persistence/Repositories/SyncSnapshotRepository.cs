using System.Data;
using System.Security.Cryptography;
using System.Text;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Sync.Dtos.Response;
using Infrastructure.Persistence.Context;
using Infrastructure.Sync;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

public class SyncSnapshotRepository : ISyncSnapshotRepository
{
    private readonly AppDbContext _context;

    public SyncSnapshotRepository(AppDbContext context)
    {
        _context = context;
    }

    public string SchemaVersion => _context.Database.GetMigrations().Last();

    public async Task<int> LatestResetMarkIdAsync(int companyId, CancellationToken cancellationToken) =>
        await _context.DataResetMarks.Where(x => x.CompanyId == companyId)
            .MaxAsync(x => (int?)x.Id, cancellationToken) ?? 0;

    public async Task AddResetMarksAsync(SnapshotResponse snapshot, int appliedMarkId, CancellationToken cancellationToken)
    {
        var marks = await _context.DataResetMarks.AsNoTracking()
            .Where(x => x.CompanyId == snapshot.CompanyId && x.Id > appliedMarkId)
            .ToListAsync(cancellationToken);
        snapshot.ResetMarkId = marks.Count == 0
            ? await LatestResetMarkIdAsync(snapshot.CompanyId, cancellationToken)
            : marks.Max(x => x.Id);
        snapshot.ResetCatalogs = marks.Any(x => x.Catalogs);
        snapshot.ResetFull = marks.Any(x => x.Full);
    }

    public async Task<SnapshotResponse> ReadAsync(
        int companyId, int? branchId, IReadOnlyDictionary<string, string> knownHashes,
        CancellationToken cancellationToken)
    {
        var response = new SnapshotResponse { CompanyId = companyId };

        // All tables are read from one picture of the database, so rows never point at rows that are missing.
        await using var transaction =
            await _context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        foreach (var name in SyncTableCatalog.Downloaded)
        {
            var table = SyncTable.Of(_context, name);
#pragma warning disable EF1002 // table and column names come from the EF model, the company id is a number
            var rows = (await _context.Database.SqlQueryRaw<string>(
                    $"SELECT COALESCE(jsonb_agg(to_jsonb(t) ORDER BY {SyncTable.Quote(table.Key, "t.")}), '[]')::text AS \"Value\" " +
                    $"FROM \"{name}\" t WHERE {SyncScope.Condition(table.Type, companyId)}")
                .ToListAsync(cancellationToken))[0];
#pragma warning restore EF1002

            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rows)));
            if (!knownHashes.TryGetValue(name, out var known) || known != hash)
                response.Tables.Add(new SnapshotTableResponse { Table = name, Hash = hash, Rows = rows });
        }

        if (branchId is { } branch)
        {
            foreach (var name in SyncTableCatalog.BranchOwned.Order(StringComparer.Ordinal))
            {
                var table = SyncTable.Of(_context, name);
                if (BranchScope.Condition(table.Type, branch) is not { } condition)
                    continue;
                var ofCompany = table.Columns.Contains("CompanyId") ? $" AND t.\"CompanyId\" = {companyId}" : "";
#pragma warning disable EF1002 // table and column names come from the EF model, the ids are numbers
                var rows = (await _context.Database.SqlQueryRaw<string>(
                        $"SELECT COALESCE(jsonb_agg(to_jsonb(t)), '[]')::text AS \"Value\" " +
                        $"FROM \"{name}\" t WHERE ({condition}){ofCompany}")
                    .ToListAsync(cancellationToken))[0];
#pragma warning restore EF1002
                if (rows != "[]")
                    response.BranchTables.Add(new SnapshotTableResponse { Table = name, Hash = "", Rows = rows });
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return response;
    }
}
