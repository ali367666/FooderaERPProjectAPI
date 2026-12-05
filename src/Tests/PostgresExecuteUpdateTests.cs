using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Infrastructure.Persistence.Repositories;
using Infrastructure.Repositories;
using Persistence.Repositories;
using Tests.Postgres;
using Xunit;

namespace Tests;

/// <summary>The bulk ExecuteUpdate / ExecuteDelete repository paths, which EF InMemory cannot run, on a real PostgreSQL.</summary>
[Collection(PostgresCollection.Name)]
public class PostgresExecuteUpdateTests
{
    private readonly PostgresFixture _pg;

    public PostgresExecuteUpdateTests(PostgresFixture pg) => _pg = pg;

    // Every test uses its own company ids, so tests sharing the container never see each other's rows.
    private static int _next = 1000;
    private static int NextCompany() => Interlocked.Add(ref _next, 10);

    [Fact]
    public async Task Mark_all_read_updates_only_the_users_unread_rows_in_the_company()
    {
        var company = NextCompany();
        var user = NextCompany();
        await using (var db = _pg.NewContext())
        {
            db.Notifications.AddRange(
                new Notification { CompanyId = company, UserId = user, Title = "a", Message = "m", Type = "t" },
                new Notification { CompanyId = company, UserId = user, Title = "b", Message = "m", Type = "t" },
                new Notification { CompanyId = company, UserId = user, Title = "read", Message = "m", Type = "t", IsRead = true },
                new Notification { CompanyId = company + 1, UserId = user, Title = "other company", Message = "m", Type = "t" },
                new Notification { CompanyId = company, UserId = user + 1, Title = "other user", Message = "m", Type = "t" });
            await db.SaveChangesAsync();
        }

        await using var work = _pg.NewContext();
        var changed = await new NotificationRepository(work).MarkAllReadAsync(user, company, default);

        Assert.Equal(2, changed);
        await using var check = _pg.NewContext();
        var rows = await check.Notifications.AsNoTracking().Where(n => n.UserId == user || n.UserId == user + 1).ToListAsync();
        Assert.True(rows.Single(n => n.Title == "a").IsRead);
        Assert.Equal(user, rows.Single(n => n.Title == "a").LastModifiedByUserId);
        Assert.NotNull(rows.Single(n => n.Title == "a").LastModifiedAtUtc);
        Assert.False(rows.Single(n => n.Title == "other company").IsRead);
        Assert.False(rows.Single(n => n.Title == "other user").IsRead);
    }

    [Fact]
    public async Task Mark_all_read_without_a_company_covers_every_company_and_a_second_call_changes_nothing()
    {
        var company = NextCompany();
        var user = NextCompany();
        await using (var db = _pg.NewContext())
        {
            db.Notifications.AddRange(
                new Notification { CompanyId = company, UserId = user, Title = "a", Message = "m", Type = "t" },
                new Notification { CompanyId = company + 1, UserId = user, Title = "b", Message = "m", Type = "t" });
            await db.SaveChangesAsync();
        }

        await using var work = _pg.NewContext();
        var repo = new NotificationRepository(work);
        Assert.Equal(2, await repo.MarkAllReadAsync(user, null, default));
        Assert.Equal(0, await repo.MarkAllReadAsync(user, null, default));
    }

    // ---- kitchen lines ----

    private async Task<List<int>> SeedLines(int company, params DateTime?[] printedAt)
    {
        await using var db = _pg.NewContext();
        var lines = printedAt.Select(p => new OrderLine { CompanyId = company, OrderId = 1, MenuItemId = 1, Quantity = 1, KitchenPrintedAt = p }).ToList();
        db.OrderLines.AddRange(lines);
        await db.SaveChangesAsync();
        return lines.Select(l => l.Id).ToList();
    }

    [Fact]
    public async Task Only_unsent_kitchen_lines_are_claimed_and_a_second_claim_gets_nothing()
    {
        var ids = await SeedLines(NextCompany(), null, null, DateTime.UtcNow.AddHours(-1));
        var at = DateTime.UtcNow;

        await using var work = _pg.NewContext();
        var repo = new OrderRepository(work);
        var claimed = await repo.ClaimKitchenLinesAsync(ids, at, default);

        Assert.Equal(ids.Take(2).OrderBy(x => x), claimed.OrderBy(x => x));
        Assert.Empty(await repo.ClaimKitchenLinesAsync(ids, DateTime.UtcNow.AddSeconds(5), default));
        await using var check = _pg.NewContext();
        Assert.NotNull((await check.OrderLines.AsNoTracking().SingleAsync(l => l.Id == ids[0])).KitchenPrintedAt);
    }

    [Fact]
    public async Task Releasing_kitchen_lines_makes_them_unsent_again_and_an_empty_list_is_a_no_op()
    {
        var ids = await SeedLines(NextCompany(), DateTime.UtcNow, DateTime.UtcNow);

        await using var work = _pg.NewContext();
        var repo = new OrderRepository(work);
        await repo.ReleaseKitchenLinesAsync(new[] { ids[0] }, default);
        await repo.ReleaseKitchenLinesAsync(Array.Empty<int>(), default);

        await using var check = _pg.NewContext();
        var rows = await check.OrderLines.AsNoTracking().Where(l => ids.Contains(l.Id)).ToDictionaryAsync(l => l.Id);
        Assert.Null(rows[ids[0]].KitchenPrintedAt);
        Assert.NotNull(rows[ids[1]].KitchenPrintedAt);
        Assert.Empty(await repo.ClaimKitchenLinesAsync(Array.Empty<int>(), DateTime.UtcNow, default));
    }

    // ---- head office, workstation ----

    [Fact]
    public async Task Making_a_branch_head_office_unmarks_the_others_of_that_company_only()
    {
        var company = NextCompany();
        int a, b, foreign;
        await using (var db = _pg.NewContext())
        {
            var ra = new Restaurant { CompanyId = company, Name = "A", IsHeadOffice = true };
            var rb = new Restaurant { CompanyId = company, Name = "B" };
            var rf = new Restaurant { CompanyId = company + 1, Name = "F", IsHeadOffice = true };
            db.Restaurants.AddRange(ra, rb, rf);
            await db.SaveChangesAsync();
            (a, b, foreign) = (ra.Id, rb.Id, rf.Id);
        }

        await using var work = _pg.NewContext();
        await new RestaurantRepository(work).SetHeadOfficeAsync(company, b, default);

        await using var check = _pg.NewContext();
        var rows = await check.Restaurants.IgnoreQueryFilters().AsNoTracking().Where(r => new[] { a, b, foreign }.Contains(r.Id)).ToDictionaryAsync(r => r.Id);
        Assert.False(rows[a].IsHeadOffice);
        Assert.True(rows[b].IsHeadOffice);
        Assert.True(rows[foreign].IsHeadOffice);
    }

    [Fact]
    public async Task Touching_a_workstation_updates_its_last_seen_only_inside_its_company()
    {
        var company = NextCompany();
        int id;
        await using (var db = _pg.NewContext())
        {
            var w = new Workstation { CompanyId = company, Name = "Kassa" };
            db.Workstations.Add(w);
            await db.SaveChangesAsync();
            id = w.Id;
        }

        await using var work = _pg.NewContext();
        var repo = new WorkstationRepository(work);
        await repo.TouchLastSeenAsync(id, company + 1, default);
        await using (var check = _pg.NewContext())
            Assert.Null((await check.Workstations.AsNoTracking().SingleAsync(w => w.Id == id)).LastSeenAtUtc);

        await repo.TouchLastSeenAsync(id, company, default);
        await using var after = _pg.NewContext();
        Assert.NotNull((await after.Workstations.AsNoTracking().SingleAsync(w => w.Id == id)).LastSeenAtUtc);
    }

    // ---- company data reset ----

    [Fact]
    public async Task Resetting_operations_deletes_the_documents_zeroes_the_figures_and_leaves_other_companies_alone()
    {
        var company = NextCompany();
        var other = company + 1;
        await using (var db = _pg.NewContext())
        {
            foreach (var c in new[] { company, other })
            {
                db.Notifications.Add(new Notification { CompanyId = c, UserId = 1, Title = "n", Message = "m", Type = "t" });
                db.FinanceEntries.Add(new FinanceEntry { CompanyId = c, Name = "f", Amount = 5, EntryDate = DateTime.UtcNow });
                db.Counterparties.Add(new Counterparty { CompanyId = c, Name = "K", CategoryId = 1, CurrentDebtAmount = 40m });
                db.RestaurantTables.Add(new RestaurantTable { CompanyId = c, RestaurantId = 1, Name = "M1", IsOccupied = true });
                db.Discounts.Add(new Discount { CompanyId = c, Code = "D" + c, Name = "d", StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow.AddDays(1), UsedCount = 3 });
            }
            await db.SaveChangesAsync();
        }

        await using var work = _pg.NewContext();
        var result = await new CompanyDataResetRepository(work).ResetAsync(company, operations: true, catalogs: false, userId: 5, default);

        Assert.Contains(result, r => r.Name == "Bildirişlər" && r.Count == 1);
        Assert.Contains(result, r => r.Name == "Maliyyə qeydləri" && r.Count == 1);
        await using var check = _pg.NewContext();
        Assert.False(await check.Notifications.AnyAsync(n => n.CompanyId == company));
        Assert.True(await check.Notifications.AnyAsync(n => n.CompanyId == other));
        Assert.Equal(0m, (await check.Counterparties.AsNoTracking().SingleAsync(c => c.CompanyId == company)).CurrentDebtAmount);
        Assert.Equal(40m, (await check.Counterparties.AsNoTracking().SingleAsync(c => c.CompanyId == other)).CurrentDebtAmount);
        Assert.False((await check.RestaurantTables.AsNoTracking().SingleAsync(t => t.CompanyId == company)).IsOccupied);
        Assert.True((await check.RestaurantTables.AsNoTracking().SingleAsync(t => t.CompanyId == other)).IsOccupied);
        Assert.Equal(0, (await check.Discounts.AsNoTracking().SingleAsync(d => d.CompanyId == company)).UsedCount);
        Assert.Equal(3, (await check.Discounts.AsNoTracking().SingleAsync(d => d.CompanyId == other)).UsedCount);
        // the catalogs were not asked for
        Assert.True(await check.Counterparties.AnyAsync(c => c.CompanyId == company));
        Assert.True(await check.AuditLogs.AnyAsync(a => a.EntityName == "CompanyData" && a.EntityId == company.ToString() && a.UserId == 5));
    }

    [Fact]
    public async Task Resetting_catalogs_deletes_them_and_counting_deletes_nothing()
    {
        var company = NextCompany();
        await using (var db = _pg.NewContext())
        {
            db.Counterparties.Add(new Counterparty { CompanyId = company, Name = "K", CategoryId = 1 });
            db.Discounts.Add(new Discount { CompanyId = company, Code = "X" + company, Name = "d", StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow.AddDays(1) });
            await db.SaveChangesAsync();
        }

        await using var work = _pg.NewContext();
        var repo = new CompanyDataResetRepository(work);
        Assert.Contains(await repo.CountCatalogsAsync(company, default), r => r.Name == "Kontragentlər" && r.Count == 1);
        Assert.True(await work.Counterparties.AnyAsync(c => c.CompanyId == company));

        await repo.ResetAsync(company, operations: false, catalogs: true, userId: null, default);

        await using var check = _pg.NewContext();
        Assert.False(await check.Counterparties.AnyAsync(c => c.CompanyId == company));
        Assert.False(await check.Discounts.AnyAsync(d => d.CompanyId == company));
    }
}
