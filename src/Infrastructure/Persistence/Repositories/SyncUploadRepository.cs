using System.Text.Json;
using System.Text.Json.Nodes;
using Application.Common.Caching;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Sync.Dtos.Request;
using Application.Sync.Dtos.Response;
using Domain.Entities.Sync;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories.SalesReports;
using Infrastructure.Sync;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Infrastructure.Persistence.Repositories;

/// <summary>
/// Saves a restaurant's rows. The server is trusted with its own branch only: a row must carry an id from the blocks
/// given to that branch, the server's company and branch, and point at nothing of another company.
/// Sending the same change twice gives the same result.
/// </summary>
public class SyncUploadRepository : ISyncUploadRepository
{
    private readonly AppDbContext _context;

    private readonly IQueryCache _cache;

    public SyncUploadRepository(AppDbContext context, IQueryCache cache)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<List<RejectedChange>> ApplyAsync(
        BranchServer server, IReadOnlyList<UploadChange> changes, CancellationToken cancellationToken)
    {
        // Blocks of every server this branch has had: a replaced computer may still hold its predecessor's rows.
        var blocks = (await _context.SyncIdBlocks
                .AsNoTracking()
                .Where(x => x.BranchServer.RestaurantId == server.RestaurantId)
                .Select(x => new { x.TableName, x.FirstId, x.LastId })
                .ToListAsync(cancellationToken))
            .ToLookup(x => x.TableName);
        bool Own(string table, int id) => blocks[table].Any(b => id >= b.FirstId && id <= b.LastId);

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        var pending = changes.OrderBy(c => c.Id).ToList();
        var rejected = new List<RejectedChange>();
        var reasons = new Dictionary<UploadChange, string>();

        // A row may need another one of the same request first (a line its order), so go round while anything gets in.
        while (pending.Count > 0)
        {
            var left = new List<UploadChange>();
            foreach (var change in pending)
            {
                await transaction.CreateSavepointAsync("row", cancellationToken);
                try
                {
                    try
                    {
                        await ApplyOneAsync(server, change, Own, cancellationToken);
                    }
                    catch (PostgresException taken) when (
                        change.Table == "Counterparties" && taken.SqlState == PostgresErrorCodes.UniqueViolation)
                    {
                        // Two branches met the same new customer: both are kept, told apart by the branch's name.
                        await transaction.RollbackToSavepointAsync("row", cancellationToken);
                        await ApplyOneAsync(server, await WithBranchNameAsync(server, change, cancellationToken), Own,
                            cancellationToken);
                    }
                    await transaction.ReleaseSavepointAsync("row", cancellationToken);
                }
                catch (Exception ex) when (ex is PostgresException or SyncRefusedException or JsonException or InvalidOperationException)
                {
                    await transaction.RollbackToSavepointAsync("row", cancellationToken);
                    reasons[change] = ex is PostgresException postgres ? postgres.MessageText : ex.Message;
                    left.Add(change);
                }
            }

            if (left.Count == pending.Count)
            {
                rejected.AddRange(left.Select(c => new RejectedChange { Table = c.Table, Id = c.Id, Reason = reasons[c] }));
                break;
            }
            pending = left;
        }

        await transaction.CommitAsync(cancellationToken);
        if (rejected.Count < changes.Count)
            await DropCachedAnswersAsync(server.CompanyId, changes);
        return rejected;
    }

    // Rows are written past the change tracker, so the cache is told here what CacheInvalidationInterceptor would have told it.
    private async Task DropCachedAnswersAsync(int companyId, IReadOnlyList<UploadChange> changes)
    {
        var tables = changes.Select(c => c.Table).ToHashSet();
        var tags = _context.Model.GetEntityTypes()
            .Where(e => e.GetTableName() is { } table && tables.Contains(table))
            .Select(e => e.ClrType.Name)
            .ToList();

        if (await ReachesFinishedDaysAsync(changes))
            tags.Add(SalesFactsProvider.PastTag);

        await _cache.InvalidateAsync(companyId, tags.Distinct(), CancellationToken.None);
    }

    // Sales made while the internet was down arrive later, possibly into days the sales report has already kept.
    private async Task<bool> ReachesFinishedDaysAsync(IReadOnlyList<UploadChange> changes)
    {
        // What was removed can no longer be asked about.
        if (changes.Any(c => c.Row is null))
            return true;

        List<int> Ids(string table) => changes.Where(c => c.Table == table).Select(c => c.Id).ToList();
        var orders = Ids("Orders")
            .Concat(changes.Where(c => c.Table is "OrderLines" or "OrderPayments").Select(OrderOf))
            .Distinct()
            .ToList();
        var returns = Ids("SaleReturns");
        var cancellations = Ids("OrderCancellations");
        var cutoff = DateTime.UtcNow - SalesFactsProvider.Grace;

        return await _context.Orders.IgnoreQueryFilters().AnyAsync(o => orders.Contains(o.Id) && o.PaidAt < cutoff)
            || await _context.SaleReturns.IgnoreQueryFilters().AnyAsync(r => returns.Contains(r.Id) && r.CreatedAtUtc < cutoff)
            || await _context.OrderCancellations.IgnoreQueryFilters()
                .AnyAsync(x => cancellations.Contains(x.Id) && x.CreatedAtUtc < cutoff);
    }

    private static int OrderOf(UploadChange change) =>
        JsonNode.Parse(change.Row!)?["OrderId"]?.GetValue<int>() ?? 0;

    private async Task ApplyOneAsync(
        BranchServer server, UploadChange change, Func<string, int, bool> own, CancellationToken cancellationToken)
    {
        if (SyncTableCatalog.ReportedColumns.TryGetValue(change.Table, out var reported))
        {
            await ApplyReportedAsync(server, change, reported, cancellationToken);
            return;
        }

        if (!SyncTableCatalog.NeedingIdBlocks.Contains(change.Table))
            throw new SyncRefusedException("Bu cədvəl restorandan qəbul edilmir.");

        var table = SyncTable.Of(_context, change.Table);
        var name = $"\"{table.Name}\"";
        // A row with a number of the branch's blocks, or one the cloud itself had of this branch before.
        var mine = own(table.Name, change.Id) || await IsOfBranchAsync(table, change.Id, server, cancellationToken);

        if (change.Row is null)
        {
            // Rows the cloud made itself are not the restaurant's to delete.
            if (mine)
                await RunAsync(
                    $"DELETE FROM {name} WHERE \"Id\" = {change.Id}" +
                    (table.Columns.Contains("CompanyId") ? $" AND \"CompanyId\" = {server.CompanyId}" : ""),
                    cancellationToken);
            return;
        }

        using var document = JsonDocument.Parse(change.Row);
        var row = document.RootElement;
        if (Number(row, "Id") != change.Id)
            throw new SyncRefusedException("Sətrin nömrəsi uyğun gəlmir.");

        if (Number(row, "CompanyId") is { } company && company != server.CompanyId)
        {
            // The installation's own administrator leaves traces in these two; they are of no use to the cloud.
            if (table.Name is "AuditLogs" or "Notifications")
                return;
            throw new SyncRefusedException("Sətir başqa şirkətə aiddir.");
        }
        if (Number(row, "RestaurantId") is { } restaurant && restaurant != server.RestaurantId)
            throw new SyncRefusedException("Sətir başqa filiala aiddir.");

        if (!mine)
        {
            if (!SyncTableCatalog.Shared.Contains(table.Name))
                throw new SyncRefusedException("Sətrin nömrəsi bu filiala verilən aralıqda deyil.");
            // Set up in the cloud: the restaurant only says whether a table is occupied.
            if (table.Name == "RestaurantTables" && row.TryGetProperty("IsOccupied", out var occupied))
                await RunAsync(
                    $"UPDATE \"RestaurantTables\" SET \"IsOccupied\" = {(occupied.GetBoolean() ? "TRUE" : "FALSE")} " +
                    $"WHERE \"Id\" = {change.Id} AND \"CompanyId\" = {server.CompanyId} AND \"RestaurantId\" = {server.RestaurantId}",
                    cancellationToken);
            return;
        }

        await EnsureNothingForeignAsync(table, row, server.CompanyId, cancellationToken);

        var discountBefore = table.Name == "Orders" ? await DiscountOfAsync(change.Id, cancellationToken) : null;

        var columns = SyncTable.Quote(table.Columns);
        var update = string.Join(", ", table.Columns.Where(c => c != "Id").Select(c => $"\"{c}\" = EXCLUDED.\"{c}\""));
#pragma warning disable EF1002 // names from the EF model; the row is a parameter
        var added = (await _context.Database
            .SqlQueryRaw<bool>(
                $"INSERT INTO {name} ({columns}) SELECT {columns} FROM jsonb_populate_record(NULL::{name}, {{0}}::jsonb) " +
                $"ON CONFLICT (\"Id\") DO UPDATE SET {update} RETURNING (xmax = 0) AS \"Value\"",
                change.Row)
            .ToListAsync(cancellationToken))[0];
#pragma warning restore EF1002

        if (table.Name == "Orders")
            await CountDiscountUseAsync(discountBefore, Number(row, "DiscountId"), server.CompanyId, cancellationToken);

        if (added && table.Name == "CounterpartyDebtEntries")
            await AddToDebtAsync(row, server.CompanyId, own, cancellationToken);
    }

    private async Task<UploadChange> WithBranchNameAsync(
        BranchServer server, UploadChange change, CancellationToken cancellationToken)
    {
        var branch = await _context.Restaurants
            .AsNoTracking()
            .Where(x => x.Id == server.RestaurantId)
            .Select(x => x.Name)
            .FirstAsync(cancellationToken);
        var row = JsonNode.Parse(change.Row!)!.AsObject();
        row["Name"] = $"{row["Name"]} ({branch})";
        return new UploadChange { Table = change.Table, Id = change.Id, Row = row.ToJsonString() };
    }

    private async Task ApplyReportedAsync(
        BranchServer server, UploadChange change, string[] reported, CancellationToken cancellationToken)
    {
        if (change.Row is null)
            return;

        var table = SyncTable.Of(_context, change.Table);
        var columns = SyncTable.Quote(reported);
#pragma warning disable EF1002 // names from the catalog and the EF model, numbers; the row is a parameter
        await _context.Database.ExecuteSqlRawAsync(
            $"UPDATE \"{table.Name}\" SET ({columns}) = ROW({SyncTable.Quote(reported, "r.")}) " +
            $"FROM jsonb_populate_record(NULL::\"{table.Name}\", {{0}}::jsonb) r " +
            $"WHERE \"{table.Name}\".\"Id\" = {change.Id} AND \"{table.Name}\".\"CompanyId\" = {server.CompanyId}",
            new object[] { change.Row }, cancellationToken);
#pragma warning restore EF1002
    }

    private async Task<bool> IsOfBranchAsync(
        SyncTable table, int id, BranchServer server, CancellationToken cancellationToken)
    {
        if (BranchScope.Condition(table.Type, server.RestaurantId) is not { } condition)
            return false;

        var ofCompany = table.Columns.Contains("CompanyId") ? $" AND \"CompanyId\" = {server.CompanyId}" : "";
#pragma warning disable EF1002 // names from the EF model and numbers
        var found = await _context.Database
            .SqlQueryRaw<int>(
                $"SELECT COUNT(*)::int AS \"Value\" FROM \"{table.Name}\" WHERE \"Id\" = {id} AND ({condition}){ofCompany}")
            .ToListAsync(cancellationToken);
#pragma warning restore EF1002
        return found[0] > 0;
    }

    private async Task<int?> DiscountOfAsync(int orderId, CancellationToken cancellationToken) =>
        await _context.Orders.AsNoTracking()
            .Where(x => x.Id == orderId)
            .Select(x => x.DiscountId)
            .FirstOrDefaultAsync(cancellationToken);

    // How often a discount was used is a total over all branches: move it by what this order changed.
    private async Task CountDiscountUseAsync(
        int? before, int? after, int companyId, CancellationToken cancellationToken)
    {
        if (before == after)
            return;
        if (before is { } left)
            await RunAsync(
                $"UPDATE \"Discounts\" SET \"UsedCount\" = GREATEST(\"UsedCount\" - 1, 0) WHERE \"Id\" = {left} AND \"CompanyId\" = {companyId}",
                cancellationToken);
        if (after is { } taken)
            await RunAsync(
                $"UPDATE \"Discounts\" SET \"UsedCount\" = \"UsedCount\" + 1 WHERE \"Id\" = {taken} AND \"CompanyId\" = {companyId}",
                cancellationToken);
    }

    // The debt of a customer of the cloud is kept as a total: add what this new entry says. A customer the restaurant
    // made sends its own total.
    private async Task AddToDebtAsync(
        JsonElement row, int companyId, Func<string, int, bool> own, CancellationToken cancellationToken)
    {
        if (Number(row, "CounterpartyId") is not { } counterparty || own("Counterparties", counterparty))
            return;

        var amount = row.GetProperty("Amount").GetDecimal();
        await _context.Database.ExecuteSqlAsync(
            $"UPDATE \"Counterparties\" SET \"CurrentDebtAmount\" = \"CurrentDebtAmount\" + {amount} WHERE \"Id\" = {counterparty} AND \"CompanyId\" = {companyId}",
            cancellationToken);
    }

    // A company's row must not be hung under another company's order, warehouse, employee and so on.
    private async Task EnsureNothingForeignAsync(
        SyncTable table, JsonElement row, int companyId, CancellationToken cancellationToken)
    {
        foreach (var foreignKey in table.Type.GetForeignKeys())
        {
            var principal = foreignKey.PrincipalEntityType;
            var principalName = principal.GetTableName();
            // Users are left out: the installation's own administrator belongs to no restaurant's company.
            if (foreignKey.Properties.Count != 1 || principalName is null or "AspNetUsers"
                || principal.FindProperty("CompanyId") is null)
                continue;

            var column = foreignKey.Properties[0].Name;
            if (Number(row, column) is not { } value)
                continue;

#pragma warning disable EF1002 // a table name of the EF model and numbers
            var foreign = await _context.Database
                .SqlQueryRaw<int>(
                    $"SELECT COUNT(*)::int AS \"Value\" FROM \"{principalName}\" WHERE \"Id\" = {value} AND \"CompanyId\" <> {companyId}")
                .ToListAsync(cancellationToken);
#pragma warning restore EF1002
            if (foreign[0] > 0)
                throw new SyncRefusedException($"Sətir başqa şirkətin məlumatına istinad edir ({column}).");
        }
    }

    private static int? Number(JsonElement row, string property) =>
        row.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt32() : null;

    private Task<int> RunAsync(string sql, CancellationToken cancellationToken)
    {
#pragma warning disable EF1002 // built from names of the EF model and numbers
        return _context.Database.ExecuteSqlRawAsync(sql, cancellationToken);
#pragma warning restore EF1002
    }
}
