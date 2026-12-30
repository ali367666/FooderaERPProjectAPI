using Application.Sync.Dtos.Response;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Sync;

/// <summary>
/// Writes the downloaded tables into the restaurant's database. The caller holds the transaction with link checking
/// switched off.
/// </summary>
public static class SnapshotWriter
{
    public static async Task WriteAsync(AppDbContext context, SnapshotResponse snapshot, CancellationToken cancellationToken)
    {
        // Only tables of our own list, whatever the cloud sends.
        var received = SyncTableCatalog.Downloaded
            .Select(name => (Table: name, Data: snapshot.Tables.FirstOrDefault(t => t.Table == name)))
            .Where(x => x.Data is not null)
            .Select(x => (Table: SyncTable.Of(context, x.Table), Data: x.Data!))
            .ToList();

        // The installation's own administrator is not part of the download; remember the roles by name, the ids
        // of the cloud's roles may differ.
        await RunAsync(context,
            "CREATE TEMP TABLE sync_admin_roles ON COMMIT DROP AS " +
            "SELECT ur.\"UserId\", r.\"NormalizedName\" FROM \"AspNetUserRoles\" ur " +
            "JOIN \"AspNetRoles\" r ON r.\"Id\" = ur.\"RoleId\" JOIN \"AspNetUsers\" u ON u.\"Id\" = ur.\"UserId\" " +
            $"WHERE u.\"CompanyId\" IS DISTINCT FROM {snapshot.CompanyId}", cancellationToken);

        // Old rows are set aside and removed, children first…
        for (var i = received.Count - 1; i >= 0; i--)
            await RemoveAsync(context, received[i].Table, received[i].Data.Rows, snapshot.CompanyId, i, cancellationToken);

        // …then the cloud's rows are put in, and the restaurant's own columns given back.
        for (var i = 0; i < received.Count; i++)
            await InsertAsync(context, received[i].Table, received[i].Data.Rows, i, cancellationToken);

        await RunAsync(context,
            "INSERT INTO \"AspNetUserRoles\" (\"UserId\", \"RoleId\") " +
            "SELECT a.\"UserId\", r.\"Id\" FROM sync_admin_roles a " +
            "JOIN \"AspNetRoles\" r ON r.\"NormalizedName\" = a.\"NormalizedName\" AND r.\"CompanyId\" IS NULL " +
            "ON CONFLICT DO NOTHING", cancellationToken);

        // What the cloud already had of this branch: added once, never over what is here.
        foreach (var data in snapshot.BranchTables.Where(t => SyncTableCatalog.BranchOwned.Contains(t.Table)))
        {
            var table = SyncTable.Of(context, data.Table);
            var columns = SyncTable.Quote(table.Columns);
#pragma warning disable EF1002 // names from the EF model; the rows are a parameter
            await context.Database.ExecuteSqlRawAsync(
                $"INSERT INTO \"{table.Name}\" ({columns}) SELECT {columns} " +
                $"FROM jsonb_populate_recordset(NULL::\"{table.Name}\", {{0}}::jsonb) ON CONFLICT DO NOTHING",
                new object[] { data.Rows }, cancellationToken);
#pragma warning restore EF1002
        }

        // A printer the cloud names for a new dish does not exist here.
        await RunAsync(context,
            "UPDATE \"MenuItems\" SET \"PrinterId\" = NULL WHERE \"PrinterId\" NOT IN (SELECT \"Id\" FROM \"Printers\")",
            cancellationToken);
        await RunAsync(context,
            "UPDATE \"MenuItems\" SET \"SetPrinterId\" = NULL WHERE \"SetPrinterId\" NOT IN (SELECT \"Id\" FROM \"Printers\")",
            cancellationToken);
    }

    private static async Task RemoveAsync(
        AppDbContext context, SyncTable table, string rows, int companyId, int index, CancellationToken cancellationToken)
    {
        var scope = SyncScope.Condition(table.Type, companyId);
        var name = $"\"{table.Name}\"";

        await RunAsync(context, $"CREATE TEMP TABLE sync_old_{index} ON COMMIT DROP AS SELECT * FROM {name} WHERE {scope}", cancellationToken);

        // A row the cloud no longer has is removed, unless the restaurant made it itself or its own records use it.
        var gone = new List<string>();
        // A hall's table deleted in the cloud goes here too, whoever made it, unless it has yet to be sent up.
        if (table.Name == "RestaurantTables")
            gone.Add($"NOT EXISTS (SELECT 1 FROM \"SyncOutboxEntries\" o WHERE o.\"TableName\" = 'RestaurantTables' " +
                     $"AND o.\"RowId\" = {name}.\"Id\")");
        else if (SyncTableCatalog.Shared.Contains(table.Name))
            gone.Add($"NOT EXISTS (SELECT 1 FROM \"SyncIdRanges\" b WHERE b.\"TableName\" = '{table.Name}' " +
                     $"AND {name}.\"Id\" BETWEEN b.\"FirstId\" AND b.\"LastId\")");
        foreach (var foreignKey in table.Type.GetReferencingForeignKeys())
        {
            var other = foreignKey.DeclaringEntityType.GetTableName()!;
            var owned = SyncTableCatalog.BranchOwned.Contains(other) || SyncTableCatalog.Shared.Contains(other);
            if (!owned || foreignKey.Properties.Count != 1 || table.Key.Count != 1)
                continue;
            var column = SyncTable.Of(context, other).Type.FindProperty(foreignKey.Properties[0].Name)!.Name;
            gone.Add($"NOT EXISTS (SELECT 1 FROM \"{other}\" r WHERE r.\"{column}\" = {name}.\"{table.Key[0]}\")");
        }

        var incoming = $"({SyncTable.Quote(table.Key, name + ".")}) IN " +
                       $"(SELECT {SyncTable.Quote(table.Key)} FROM jsonb_populate_recordset(NULL::{name}, {{0}}::jsonb))";
        var removable = gone.Count == 0 ? "TRUE" : string.Join(" AND ", gone);

#pragma warning disable EF1002 // names from the EF model; the rows are a parameter
        await context.Database.ExecuteSqlRawAsync(
            $"DELETE FROM {name} WHERE ({scope}) AND ({incoming} OR ({removable}))",
            new object[] { rows }, cancellationToken);
#pragma warning restore EF1002
    }

    private static async Task InsertAsync(
        AppDbContext context, SyncTable table, string rows, int index, CancellationToken cancellationToken)
    {
        var name = $"\"{table.Name}\"";
        var columns = SyncTable.Quote(table.Columns);

#pragma warning disable EF1002
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO {name} ({columns}) SELECT {columns} FROM jsonb_populate_recordset(NULL::{name}, {{0}}::jsonb)",
            new object[] { rows }, cancellationToken);
#pragma warning restore EF1002

        if (SyncTableCatalog.KeptColumns.TryGetValue(table.Name, out var kept))
        {
            var set = string.Join(", ", kept.Select(c => $"\"{c}\" = o.\"{c}\""));
            var same = string.Join(" AND ", table.Key.Select(k => $"{name}.\"{k}\" = o.\"{k}\""));
            await RunAsync(context, $"UPDATE {name} SET {set} FROM sync_old_{index} o WHERE {same}", cancellationToken);
        }

        // So that a row made here by mistake does not take an id the cloud already uses.
        if (table.Key is ["Id"] && !SyncTableCatalog.NeedingIdBlocks.Contains(table.Name))
            await RunAsync(context,
                $"SELECT setval(s, GREATEST((SELECT COALESCE(MAX(\"Id\"), 0) FROM {name}), 1)) " +
                $"FROM (SELECT pg_get_serial_sequence('public.\"{table.Name}\"', 'Id')::regclass AS s) q WHERE s IS NOT NULL",
                cancellationToken);
    }

    private static Task<int> RunAsync(AppDbContext context, string sql, CancellationToken cancellationToken)
    {
#pragma warning disable EF1002 // built only from names of the EF model and numbers
        return context.Database.ExecuteSqlRawAsync(sql, cancellationToken);
#pragma warning restore EF1002
    }
}
