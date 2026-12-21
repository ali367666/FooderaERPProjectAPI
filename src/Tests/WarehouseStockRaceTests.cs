using Domain.Entities.WarehouseAndStock;
using Infrastructure.Persistence.Context;
using Infrastructure.Sync;
using Microsoft.EntityFrameworkCore;
using Tests.Postgres;
using Xunit;

namespace Tests;

/// <summary>Two waiters take the last cola at the same moment: only one of them may get it.</summary>
[Collection(PostgresCollection.Name)]
public class WarehouseStockRaceTests
{
    private readonly PostgresFixture _pg;

    public WarehouseStockRaceTests(PostgresFixture pg) => _pg = pg;

    [Fact]
    public async Task The_second_of_two_orders_taking_the_last_item_is_refused()
    {
        int id;
        await using (var seed = _pg.NewContext())
        {
            var row = new WarehouseStock { CompanyId = 9100, WarehouseId = 1, StockItemId = 1, Quantity = 1m, UnitId = 1 };
            seed.WarehouseStocks.Add(row);
            await seed.SaveChangesAsync();
            id = row.Id;
        }

        await using var first = _pg.NewContext();
        await using var second = _pg.NewContext();
        var a = await first.WarehouseStocks.SingleAsync(s => s.Id == id);
        var b = await second.WarehouseStocks.SingleAsync(s => s.Id == id);

        a.Quantity -= 1m;
        b.Quantity -= 1m;
        await first.SaveChangesAsync();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        await using var check = _pg.NewContext();
        Assert.Equal(0m, (await check.WarehouseStocks.AsNoTracking().SingleAsync(s => s.Id == id)).Quantity);
    }

    [Fact]
    public void Sync_never_copies_the_row_version_column()
    {
        using var db = _pg.NewContext();

        var columns = SyncTable.Of(db, "WarehouseStocks").Columns;

        Assert.DoesNotContain("xmin", columns);
        Assert.Contains("Quantity", columns);
    }
}
