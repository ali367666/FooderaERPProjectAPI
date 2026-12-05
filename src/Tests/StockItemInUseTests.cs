using Domain.Entities;
using Domain.Entities.WarehouseAndStock;
using Infrastructure.Persistence.Context;
using Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Tests;

/// <summary>The "is this stock item used anywhere" check that stops a delete, run against a real (in-memory) context.</summary>
public class StockItemInUseTests
{
    private readonly AppDbContext _db = new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private StockItemRepository Repo() => new(_db);

    [Fact]
    public async Task An_item_nothing_refers_to_is_not_in_use()
        => Assert.False(await Repo().IsInUseAsync(1, default));

    [Fact]
    public async Task A_recipe_line_a_menu_product_stock_on_hand_or_a_purchase_make_it_in_use()
    {
        _db.MenuItemRecipeLines.Add(new MenuItemRecipeLine { StockItemId = 10 });
        _db.MenuItems.Add(new MenuItem { Name = "M", StockItemId = 11 });
        _db.WarehouseStocks.Add(new WarehouseStock { StockItemId = 12 });
        _db.StockPurchaseLines.Add(new StockPurchaseLine { StockItemId = 13 });
        _db.StockMovements.Add(new StockMovement { StockItemId = 14 });
        _db.StockWriteOffs.Add(new StockWriteOff { StockItemId = 15 });
        await _db.SaveChangesAsync();

        foreach (var id in new[] { 10, 11, 12, 13, 14, 15 })
            Assert.True(await Repo().IsInUseAsync(id, default), $"item {id}");
        Assert.False(await Repo().IsInUseAsync(99, default));
    }
}
