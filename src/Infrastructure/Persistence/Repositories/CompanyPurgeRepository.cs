using Application.Common.Interfaces.Abstracts.Repositories;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Persistence.Repositories;

/// <summary>
/// Removes a company and everything that belongs to it. The tables are not listed by hand: the EF model says which table points
/// at which, so a table added later is covered automatically. A row belongs to the company when it carries its CompanyId or points
/// at a row that belongs to it; those row keys are collected top-down into temporary tables and deleted bottom-up.
/// </summary>
public class CompanyPurgeRepository : ICompanyPurgeRepository
{
    private readonly AppDbContext _db;
    private readonly Application.Common.Interfaces.Abstracts.Services.IQueryCache? _cache;

    public CompanyPurgeRepository(AppDbContext db, Application.Common.Interfaces.Abstracts.Services.IQueryCache? cache = null)
    {
        _db = db;
        _cache = cache;
    }

    private sealed class Node
    {
        public required IEntityType Type { get; init; }
        public required string Table { get; init; }
        public string? KeyColumn { get; set; }
        public string? KeyType { get; set; }
        public List<string> CompanyColumns { get; } = new();
        public List<(string Column, Node Principal, string PrincipalColumn, bool Required)> Parents { get; } = new();
        public int Index { get; set; }
        public string Temp => $"\"own_{Index}\"";
        public bool HasTemp { get; set; }
        /// <summary>SQL of the rows that stay.</summary>
        public string? Keep { get; set; }
    }

    public async Task PurgeAsync(int companyId, CancellationToken ct)
    {
        await PurgeCoreAsync(companyId, null, ct);

        // Raw SQL deleted the rows without the change tracker: drop every cached answer of the company.
        if (_cache is not null)
            await _cache.InvalidateAsync(companyId, new[] { Application.Common.Caching.CacheTag.CompanyWide }, CancellationToken.None);
    }

    /// <summary>What a company keeps when it is put back to how a new one starts.</summary>
    private static readonly string[] KeptOnReset =
    [
        "CompanyLicenses", "LicensePayments", "CompanyDeposits", "BranchServers", "SyncIdBlocks", "TrustedDevices",
        "AuditLogs", "DataResetMarks",
    ];

    public async Task ResetToNewAsync(int companyId, int? keepUserId, CancellationToken ct)
    {
        await PurgeCoreAsync(companyId, new ResetToNew(keepUserId), ct);
        if (_cache is not null)
            await _cache.InvalidateAsync(companyId, new[] { Application.Common.Caching.CacheTag.CompanyWide }, CancellationToken.None);
    }

    private sealed record ResetToNew(int? KeepUserId);

    private void MarkKept(List<Node> nodes, int companyId, ResetToNew reset)
    {
        var superAdmin = Domain.Constants.AppRoles.CompanySuperAdmin.ToUpperInvariant();
        foreach (var node in nodes)
        {
            var name = node.Type.GetTableName()!;
            if (KeptOnReset.Contains(name))
                node.Keep = "TRUE";
            else if (name == "AspNetUsers")
                // The platform team's account of the company, and whoever is doing this: nobody locks themself out.
                node.Keep = $"\"Id\" = {reset.KeepUserId ?? 0} OR \"Id\" IN (SELECT ur.\"UserId\" FROM \"AspNetUserRoles\" ur " +
                    $"JOIN \"AspNetRoles\" r ON r.\"Id\" = ur.\"RoleId\" WHERE r.\"CompanyId\" IS NULL AND r.\"NormalizedName\" = '{superAdmin}')";
            else if (name == "Restaurants")
                // The main branch, and any branch whose server is connected: it stays connected.
                node.Keep = $"\"IsHeadOffice\" OR \"Id\" IN (SELECT \"RestaurantId\" FROM \"BranchServers\" WHERE \"CompanyId\" = {companyId})";
        }
    }

    private async Task PurgeCoreAsync(int companyId, ResetToNew? reset, CancellationToken ct)
    {
        var nodes = BuildNodes(out var companyTable);
        if (reset is not null)
            MarkKept(nodes, companyId, reset);
        var ordered = Sort(nodes);

        _db.Database.SetCommandTimeout(TimeSpan.FromMinutes(5));
        await _db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();
            await using var transaction = await _db.Database.BeginTransactionAsync(ct);
            // Which module the company uses is not a setting it chooses: it outlives a reset.
            var isStore = reset is not null && await _db.CompanySettings.AsNoTracking()
                .AnyAsync(x => x.CompanyId == companyId && x.ModuleDataSecimi, ct);

            // Top-down: collect the keys of the rows that belong to the company (twice, so a cycle between tables settles).
            foreach (var node in ordered)
            {
                node.HasTemp = false;
                if (node.KeyColumn is not null && Condition(node, companyId) is not null)
                {
                    node.HasTemp = true;
                    await _db.Database.ExecuteSqlRawAsync($"CREATE TEMP TABLE {node.Temp} (\"k\" {node.KeyType} NOT NULL) ON COMMIT DROP", ct);
                }
            }

            for (var pass = 0; pass < 2; pass++)
                foreach (var node in ordered.Where(n => n.HasTemp))
                    await _db.Database.ExecuteSqlRawAsync(
                        $"INSERT INTO {node.Temp} SELECT \"{node.KeyColumn}\" FROM {node.Table} WHERE ({Condition(node, companyId)}) " +
                        $"AND \"{node.KeyColumn}\" NOT IN (SELECT \"k\" FROM {node.Temp})", ct);

            // An optional link to a row that is going away is cut first, so only the required links decide the order.
            foreach (var node in ordered)
                foreach (var (column, principal, principalColumn, required) in node.Parents)
                    if (!required && principal.HasTemp && principal.KeyColumn == principalColumn)
                        await _db.Database.ExecuteSqlRawAsync(
                            $"UPDATE {node.Table} SET \"{column}\" = NULL WHERE \"{column}\" IN (SELECT \"k\" FROM {principal.Temp})", ct);

            // Bottom-up: rows that point at others go first.
            for (var i = ordered.Count - 1; i >= 0; i--)
            {
                var node = ordered[i];
                var condition = Condition(node, companyId);
                if (condition is null) continue;
                var sql = node.HasTemp
                    ? $"DELETE FROM {node.Table} WHERE \"{node.KeyColumn}\" IN (SELECT \"k\" FROM {node.Temp})"
                    : $"DELETE FROM {node.Table} WHERE {condition}";
                await _db.Database.ExecuteSqlRawAsync(sql, ct);
            }

            if (reset is null)
            {
                await _db.Database.ExecuteSqlRawAsync($"DELETE FROM {companyTable} WHERE \"Id\" = {companyId}", ct);
            }
            else
            {
                if (isStore)
                    _db.CompanySettings.Add(new Domain.Entities.CompanySettings { CompanyId = companyId, ModuleDataSecimi = true });
                _db.DataResetMarks.Add(new Domain.Entities.Sync.DataResetMark
                {
                    CompanyId = companyId, Catalogs = true, Full = true, CreatedAtUtc = DateTime.UtcNow,
                });
                await _db.SaveChangesAsync(ct);
            }

            await transaction.CommitAsync(ct);
        });
    }

    private static string? Condition(Node node, int companyId)
    {
        if (node.Keep == "TRUE") return null;
        var parts = node.CompanyColumns.Select(c => $"\"{c}\" = {companyId}").ToList();
        foreach (var (column, principal, principalColumn, _) in node.Parents)
            if (principal.HasTemp && principal.KeyColumn == principalColumn)
                parts.Add($"\"{column}\" IN (SELECT \"k\" FROM {principal.Temp})");
        if (parts.Count == 0) return null;
        var owned = string.Join(" OR ", parts);
        return node.Keep is null ? owned : $"({owned}) AND NOT ({node.Keep})";
    }

    private List<Node> BuildNodes(out string companyTable)
    {
        var nodes = new Dictionary<IEntityType, Node>();
        string? company = null;

        foreach (var type in _db.Model.GetEntityTypes())
        {
            if (type.BaseType is not null || type.IsOwned()) continue;
            if (type.GetTableName() is null) continue;
            var qualified = Qualify(type);
            if (type.ClrType == typeof(Domain.Entities.Company))
            {
                company = qualified;
                continue;
            }
            nodes[type] = new Node { Type = type, Table = qualified };
        }

        foreach (var node in nodes.Values)
        {
            var store = StoreObjectIdentifier.Create(node.Type, StoreObjectType.Table)!.Value;
            var key = node.Type.FindPrimaryKey();
            if (key is { Properties.Count: 1 })
            {
                node.KeyColumn = key.Properties[0].GetColumnName(store);
                node.KeyType = key.Properties[0].GetColumnType(store);
            }

            if (node.Type.FindProperty("CompanyId") is { } companyId && companyId.GetColumnName(store) is { } companyColumn)
                node.CompanyColumns.Add(companyColumn);

            foreach (var fk in node.Type.GetForeignKeys())
            {
                if (fk.Properties.Count != 1) continue;
                var principalRoot = fk.PrincipalEntityType.GetRootType();
                var column = fk.Properties[0].GetColumnName(store);
                if (column is null) continue;

                if (principalRoot.ClrType == typeof(Domain.Entities.Company))
                {
                    if (!node.CompanyColumns.Contains(column)) node.CompanyColumns.Add(column);
                }
                else if (principalRoot != node.Type && nodes.TryGetValue(principalRoot, out var parent))
                {
                    var principalStore = StoreObjectIdentifier.Create(principalRoot, StoreObjectType.Table)!.Value;
                    var principalColumn = fk.PrincipalKey.Properties[0].GetColumnName(principalStore);
                    if (principalColumn is not null) node.Parents.Add((column, parent, principalColumn, !fk.Properties[0].IsNullable));
                }
            }
        }

        companyTable = company ?? throw new InvalidOperationException("The Company table is not part of the model.");
        return nodes.Values.ToList();
    }

    private static string Qualify(IEntityType type)
    {
        var schema = type.GetSchema();
        return schema is null ? $"\"{type.GetTableName()}\"" : $"\"{schema}\".\"{type.GetTableName()}\"";
    }

    /// <summary>Parents before the tables that point at them (required links only); a cycle is broken one table at a time.</summary>
    private static List<Node> Sort(List<Node> nodes)
    {
        var remaining = nodes.ToList();
        var result = new List<Node>();
        int Waiting(Node n) => n.Parents.Count(p => p.Required && p.Principal != n && remaining.Contains(p.Principal));
        while (remaining.Count > 0)
        {
            var next = remaining.FirstOrDefault(n => Waiting(n) == 0) ?? remaining.OrderBy(Waiting).First();
            result.Add(next);
            remaining.Remove(next);
        }
        for (var i = 0; i < result.Count; i++) result[i].Index = i;
        return result;
    }
}
