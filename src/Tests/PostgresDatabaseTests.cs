using Domain.Entities;
using Domain.Entities.StoreMode;
using Infrastructure.Persistence.Context;
using Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.Extensions.DependencyInjection;
using Persistence.Repositories;
using Tests.Postgres;
using Xunit;

namespace Tests;

/// <summary>What only a real PostgreSQL can show: the migration itself, row-version concurrency, deleting a company and how letters compare.</summary>
[Collection(PostgresCollection.Name)]
public class PostgresDatabaseTests
{
    private readonly PostgresFixture _pg;

    public PostgresDatabaseTests(PostgresFixture pg) => _pg = pg;

    private static int _next = 200000;
    private static int NextId() => Interlocked.Add(ref _next, 100);

    private static Company NewCompany(int id) => new() { Id = id, CompanyCode = $"P{id}", Name = $"Company {id}", CountryCode = "AZ" };

    // ---- migrations ----

    [Fact]
    public async Task The_migrations_build_the_whole_schema_on_an_empty_database()
    {
        await using var db = _pg.NewEmptyDatabase();

        await db.Database.MigrateAsync();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.Equal(0, await db.Companies.CountAsync());           // a table the migration created is usable
        Assert.Equal(0, await db.StoreStockBalances.CountAsync());  // including the one with the xmin row version
        await db.Database.EnsureDeletedAsync();
    }

    [Fact]
    public void The_model_has_no_change_that_is_missing_from_the_migrations()
    {
        using var db = _pg.NewContext();
        var snapshot = db.GetService<IMigrationsAssembly>().ModelSnapshot!.Model;
        if (snapshot is IMutableModel mutable) snapshot = mutable.FinalizeModel();
        snapshot = db.GetService<IModelRuntimeInitializer>().Initialize(snapshot);

        var differences = db.GetService<IMigrationsModelDiffer>().GetDifferences(
            snapshot.GetRelationalModel(), db.GetService<IDesignTimeModel>().Model.GetRelationalModel());

        Assert.True(differences.Count == 0,
            "The model changed since the last migration; run `dotnet ef migrations add <Name>`. First difference: " + differences.FirstOrDefault()?.GetType().Name);
    }

    // ---- concurrency ----

    [Fact]
    public async Task Two_sales_taking_the_same_stock_at_once_cannot_both_succeed()
    {
        var id = NextId();
        await using (var seed = _pg.NewContext())
        {
            seed.StoreStockBalances.Add(new StoreStockBalance { CompanyId = id, WarehouseId = 1, StoreProductId = id, Quantity = 10 });
            await seed.SaveChangesAsync();
        }

        await using var first = _pg.NewContext();
        await using var second = _pg.NewContext();
        var a = await first.StoreStockBalances.SingleAsync(x => x.CompanyId == id);
        var b = await second.StoreStockBalances.SingleAsync(x => x.CompanyId == id);
        a.Quantity -= 4;
        b.Quantity -= 7;

        await first.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());

        await using var check = _pg.NewContext();
        Assert.Equal(6, (await check.StoreStockBalances.SingleAsync(x => x.CompanyId == id)).Quantity);
    }

    // ---- deleting a company ----

    [Fact]
    public async Task Deleting_a_company_removes_all_of_its_rows_and_nothing_of_another_company()
    {
        var gone = NextId();
        var kept = NextId();
        await using (var db = _pg.NewStrictContext())
        {
            foreach (var c in new[] { gone, kept })
            {
                db.Companies.Add(NewCompany(c));
                db.Restaurants.Add(new Restaurant { Id = c, CompanyId = c, Name = $"R{c}" });
                db.Departments.Add(new Department { Id = c, CompanyId = c, Name = $"D{c}" });
                await db.SaveChangesAsync();
                db.Positions.Add(new Position { Id = c, CompanyId = c, Name = $"P{c}", DepartmentId = c });
                await db.SaveChangesAsync();
                db.Employees.Add(new Employee
                {
                    Id = c, CompanyId = c, FirstName = "A", LastName = "B", HireDate = DateTime.UtcNow,
                    DepartmentId = c, PositionId = c, RestaurantId = c
                });
                await db.SaveChangesAsync();
            }
        }

        await using (var db = _pg.NewStrictContext())
            await new CompanyPurgeRepository(db).PurgeAsync(gone, default);

        await using var check = _pg.NewStrictContext();
        Assert.False(await check.Companies.AnyAsync(x => x.Id == gone));
        Assert.False(await check.Employees.AnyAsync(x => x.CompanyId == gone));
        Assert.False(await check.Departments.AnyAsync(x => x.CompanyId == gone));
        Assert.True(await check.Companies.AnyAsync(x => x.Id == kept));
        Assert.True(await check.Employees.AnyAsync(x => x.CompanyId == kept));
        Assert.True(await check.Restaurants.AnyAsync(x => x.CompanyId == kept));
    }

    // ---- letters ----

    [Theory]
    [InlineData("Çay", "çay")]
    [InlineData("Çay", "ÇAY")]
    [InlineData("Şəhər", "ŞƏHƏR")]
    [InlineData("ŞƏHƏR", "şəhər")]
    [InlineData("Ədalət", "ƏDALƏT")]
    [InlineData("Ağ", "AĞ")]
    [InlineData("Üzüm", "ÜZÜM")]
    [InlineData("Ömür", "ÖMÜR")]
    [InlineData("Süd", "süd")]
    [InlineData("Süd", "  süd ")]
    [InlineData("İstanbul", "İSTANBUL")]
    [InlineData("İstanbul", "istanbul")]
    // Not covered on purpose: "Işıq" typed as "IŞIQ". A capital I lowers to a dotted i, so it never meets the dotless ı;
    // SQL Server's default collation behaved the same way, so nothing got worse with PostgreSQL.
    [InlineData("Işıq", "işıq")]
    public async Task A_name_is_found_whatever_the_letter_case(string stored, string typed)
    {
        var id = NextId();
        await using (var db = _pg.NewContext())
        {
            db.Departments.Add(new Department { Id = id, CompanyId = id, Name = stored });
            await db.SaveChangesAsync();
        }

        await using var work = _pg.NewContext();

        Assert.True(await new DepartmentRepository(work).ExistsByNameAsync(id, typed.Trim(), default));
    }

    [Fact]
    public async Task A_name_of_another_company_is_not_a_duplicate()
    {
        var id = NextId();
        await using (var db = _pg.NewContext())
        {
            db.Departments.Add(new Department { Id = id, CompanyId = id, Name = "Mətbəx" });
            await db.SaveChangesAsync();
        }

        await using var work = _pg.NewContext();

        Assert.False(await new DepartmentRepository(work).ExistsByNameAsync(id + 1, "mətbəx", default));
    }
}
