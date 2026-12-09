using Domain.Entities;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Costing;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Tests;

/// <summary>FIFO / LIFO costing: which delivery a sale is taken from decides the cost of the sale.</summary>
public class StoreCostLayerEngineTests
{
    private const int Company = 1;
    private static readonly DateTime Day1 = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly StoreCostLayerEngine _engine;

    public StoreCostLayerEngineTests() => _engine = new StoreCostLayerEngine(_db);

    private void Method(StoreCostMethod method, int company = Company)
    {
        _db.CompanySettings.Add(new CompanySettings { CompanyId = company, StoreCostMethod = method });
        _db.SaveChanges();
    }

    private static StoreStockMovement Move(decimal quantity, decimal unitCost, int day = 1, int company = Company) => new()
    {
        CompanyId = company, WarehouseId = 1, StoreProductId = 1, Quantity = quantity, UnitCost = unitCost,
        CreatedAtUtc = Day1.AddDays(day),
    };

    private async Task In(decimal quantity, decimal cost, int day)
    {
        await _engine.ApplyAsync(Move(quantity, cost, day), default);
        await _db.SaveChangesAsync();
    }

    [Fact]
    public async Task The_weighted_average_company_keeps_no_layers_and_the_cost_is_untouched()
    {
        var sale = Move(-3, 7m);

        await _engine.ApplyAsync(Move(10, 5m), default);
        await _engine.ApplyAsync(sale, default);

        Assert.Empty(_db.StoreCostLayers.Local);
        Assert.Equal(7m, sale.UnitCost);
    }

    [Fact]
    public async Task FIFO_sells_the_oldest_delivery_first_and_prices_the_sale_by_it()
    {
        Method(StoreCostMethod.Fifo);
        await In(10, 2m, 1);
        await In(10, 4m, 2);
        var sale = Move(-15, 99m, 3);

        await _engine.ApplyAsync(sale, default);
        await _db.SaveChangesAsync();

        Assert.Equal(Math.Round((10 * 2m + 5 * 4m) / 15, 4), sale.UnitCost);
        Assert.Equal(new[] { 0m, 5m }, _db.StoreCostLayers.OrderBy(l => l.ReceivedAtUtc).Select(l => l.RemainingQuantity).ToArray());
    }

    [Fact]
    public async Task LIFO_sells_the_newest_delivery_first()
    {
        Method(StoreCostMethod.Lifo);
        await In(10, 2m, 1);
        await In(10, 4m, 2);
        var sale = Move(-15, 99m, 3);

        await _engine.ApplyAsync(sale, default);
        await _db.SaveChangesAsync();

        Assert.Equal(Math.Round((10 * 4m + 5 * 2m) / 15, 4), sale.UnitCost);
        Assert.Equal(new[] { 5m, 0m }, _db.StoreCostLayers.OrderBy(l => l.ReceivedAtUtc).Select(l => l.RemainingQuantity).ToArray());
    }

    [Fact]
    public async Task Goods_that_have_no_layer_are_priced_by_what_the_caller_worked_out()
    {
        Method(StoreCostMethod.Fifo);
        await In(2, 3m, 1);
        var sale = Move(-5, 10m, 2);                               // 2 from the layer, 3 from stock that had no layer

        await _engine.ApplyAsync(sale, default);

        Assert.Equal(Math.Round((2 * 3m + 3 * 10m) / 5, 4), sale.UnitCost);
    }

    [Fact]
    public async Task Layers_made_in_the_same_unit_of_work_are_used_before_they_are_saved()
    {
        Method(StoreCostMethod.Fifo);
        var sale = Move(-4, 99m, 2);

        await _engine.ApplyAsync(Move(10, 6m, 1), default);        // not saved yet
        await _engine.ApplyAsync(sale, default);

        Assert.Equal(6m, sale.UnitCost);
        Assert.Equal(6m, _db.StoreCostLayers.Local.Single().RemainingQuantity);
    }

    [Fact]
    public async Task A_zero_movement_and_another_companys_layers_change_nothing()
    {
        Method(StoreCostMethod.Fifo);
        await In(10, 2m, 1);
        var other = Move(-3, 50m, 2, company: 2);
        Method(StoreCostMethod.Fifo, company: 2);

        await _engine.ApplyAsync(Move(0, 1m), default);
        await _engine.ApplyAsync(other, default);

        Assert.Equal(50m, other.UnitCost);                          // company 2 has no layers of its own
        Assert.Equal(10m, _db.StoreCostLayers.Single(l => l.CompanyId == Company).RemainingQuantity);
    }

    [Fact]
    public async Task Turning_it_on_makes_the_stock_in_hand_the_opening_layers()
    {
        _db.StoreProducts.Add(new StoreProduct { Id = 1, CompanyId = Company, Name = "Süd", AverageCost = 0m, PurchasePrice = 3m });
        _db.StoreStockBalances.Add(new StoreStockBalance { CompanyId = Company, WarehouseId = 1, StoreProductId = 1, Quantity = 8, RowVersion = new byte[8] });
        _db.StoreStockBalances.Add(new StoreStockBalance { CompanyId = Company, WarehouseId = 1, StoreProductId = 2, Quantity = 0, RowVersion = new byte[8] });
        _db.StoreCostLayers.Add(new StoreCostLayer { CompanyId = Company, WarehouseId = 1, StoreProductId = 1, RemainingQuantity = 1, OriginalQuantity = 1, UnitCost = 1m });
        await _db.SaveChangesAsync();

        await _engine.ResetAndSeedAsync(Company, default);
        await _db.SaveChangesAsync();

        var layer = Assert.Single(_db.StoreCostLayers);
        Assert.True(layer.IsOpeningBalance);
        Assert.Equal(8m, layer.RemainingQuantity);
        Assert.Equal(3m, layer.UnitCost);                           // no average yet, so the purchase price
    }

    [Fact]
    public async Task Going_back_to_the_average_drops_only_that_companys_layers()
    {
        _db.StoreCostLayers.Add(new StoreCostLayer { CompanyId = Company, WarehouseId = 1, StoreProductId = 1, RemainingQuantity = 1 });
        _db.StoreCostLayers.Add(new StoreCostLayer { CompanyId = 2, WarehouseId = 1, StoreProductId = 1, RemainingQuantity = 1 });
        await _db.SaveChangesAsync();

        await _engine.DropLayersAsync(Company, default);
        await _db.SaveChangesAsync();

        Assert.Equal(2, Assert.Single(_db.StoreCostLayers).CompanyId);
    }

    [Fact]
    public async Task The_method_is_remembered_until_it_is_forgotten()
    {
        Assert.Equal(StoreCostMethod.Average, await _engine.GetMethodAsync(Company, default));
        Method(StoreCostMethod.Lifo);

        Assert.Equal(StoreCostMethod.Average, await _engine.GetMethodAsync(Company, default));
        _engine.Forget(Company);
        Assert.Equal(StoreCostMethod.Lifo, await _engine.GetMethodAsync(Company, default));
    }
}
