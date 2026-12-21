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
    }

    public async Task PurgeAsync(int companyId, CancellationToken ct)
    {
        await PurgeCoreAsync(companyId, ct);

        // Raw SQL deleted the rows without the change tracker: drop every cached answer of the company.
        if (_cache is not null)
            await _cache.InvalidateAsync(companyId, new[] { Application.Common.Caching.CacheTag.CompanyWide }, CancellationToken.None);
    }

    private async Task PurgeCoreAsync(int companyId, CancellationToken ct)
    {
        var nodes = BuildNodes(out var companyTable);
        var ordered = Sort(nodes);

        _db.Database.SetCommandTimeout(TimeSpan.FromMinutes(5));
        await _db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();
            await using var transaction = await _db.Database.BeginTransactionAsync(ct);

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

            await _db.Database.ExecuteSqlRawAsync($"DELETE FROM {companyTable} WHERE \"Id\" = {companyId}", ct);
            await transaction.CommitAsync(ct);
        });
    }

    private static string? Condition(Node node, int companyId)
    {
        var parts = node.CompanyColumns.Select(c => $"\"{c}\" = {companyId}").ToList();
        foreach (var (column, principal, principalColumn, _) in node.Parents)
            if (principal.HasTemp && principal.KeyColumn == principalColumn)
                parts.Add($"\"{column}\" IN (SELECT \"k\" FROM {principal.Temp})");
        return parts.Count == 0 ? null : string.Join(" OR ", parts);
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
