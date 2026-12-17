using Application.Common.Exceptions;
using Domain.Entities;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Repositories;
using Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Persistence.Repositories;
using Xunit;
using StockRow = Domain.Entities.WarehouseAndStock.WarehouseStock;

namespace Tests;

/// <summary>
/// The promise behind recipes: a burger is made of one bun, there are ten buns, one burger is ordered - nine buns are left, and the
/// movement says why. Runs the real consumption service on the InMemory database.
/// </summary>
public class RecipeConsumptionTests
{
    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly RecipeStockDeductionService _service;

    public RecipeConsumptionTests()
    {
        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = 1, Name = "Mərkəz" });
        _db.RestaurantTables.Add(new RestaurantTable { Id = 1, CompanyId = 1, RestaurantId = 1, Name = "Masa 1", Capacity = 4 });
        _db.Employees.Add(new Employee { Id = 1, CompanyId = 1, FirstName = "Aygün", LastName = "Əliyeva" });
        _db.Warehouses.Add(new Warehouse { Id = 1, CompanyId = 1, RestaurantId = 1, Name = "Mətbəx anbarı", Type = WarehouseType.Restaurant });
        _db.MenuCategories.Add(new MenuCategory { Id = 1, CompanyId = 1, Name = "Burgerlər" });
        _db.StockItems.Add(new StockItem { Id = 1, CompanyId = 1, Name = "Çörək", Unit = UnitOfMeasure.Piece });
        _db.StockItems.Add(new StockItem { Id = 2, CompanyId = 1, Name = "Ət", Unit = UnitOfMeasure.Piece });
        _db.MenuItems.Add(new MenuItem { Id = 1, CompanyId = 1, MenuCategoryId = 1, Name = "Burger" });
        _db.MenuItemRecipeLines.Add(new MenuItemRecipeLine { Id = 1, CompanyId = 1, MenuItemId = 1, StockItemId = 1, QuantityPerPortion = 1m, Unit = UnitOfMeasure.Piece });
        _db.WarehouseStocks.Add(new StockRow { Id = 1, CompanyId = 1, WarehouseId = 1, StockItemId = 1, Quantity = 10m, UnitId = 1 });
        _db.SaveChanges();

        _service = new RecipeStockDeductionService(
            new OrderRepository(_db), new MenuItemRecipeRepository(_db), new WarehouseRepository(_db), new StockMovementRepository(_db), _db);
    }

    private OrderLine Order(int quantity = 1)
    {
        var order = new Order { Id = 1, CompanyId = 1, OrderNumber = "O-1", RestaurantId = 1, TableId = 1, WaiterId = 1 };
        var line = new OrderLine { Id = 1, CompanyId = 1, MenuItemId = 1, Quantity = quantity };
        order.Lines.Add(line);
        _db.Orders.Add(order);
        _db.SaveChanges();
        return _db.OrderLines.Include(l => l.MenuItem).Single();
    }

    private decimal Buns() => _db.WarehouseStocks.AsNoTracking().Single(s => s.StockItemId == 1).Quantity;

    [Fact]
    public async Task One_burger_with_one_bun_in_its_recipe_leaves_nine_of_ten_buns_and_a_movement()
    {
        var line = Order(1);

        await _service.DeductForOrderLineAsync(line, default);
        await _db.SaveChangesAsync();

        Assert.Equal(9m, Buns());
        Assert.True(line.IsStockDeducted);
        var movement = _db.StockMovements.AsNoTracking().Single();
        Assert.Equal((StockMovementType.OrderConsumptionOut, 1m, 1, 1), (movement.Type, movement.Quantity, movement.StockItemId, movement.FromWarehouseId));
        Assert.Equal("O-1", movement.SourceDocumentNo);
    }

    [Fact]
    public async Task A_size_takes_the_recipe_as_many_times_as_its_factor_says()
    {
        var line = Order(2);
        line.VariantFactor = 0.6m;

        await _service.DeductForOrderLineAsync(line, default);
        await _db.SaveChangesAsync();

        Assert.Equal(10m - 1.2m, Buns());
    }

    [Fact]
    public async Task Putting_a_sized_line_back_returns_what_the_size_took()
    {
        var line = Order(2);
        line.VariantFactor = 1.3m;
        await _service.DeductForOrderLineAsync(line, default);
        await _db.SaveChangesAsync();

        await _service.RestoreForOrderLineAsync(line, default);
        await _db.SaveChangesAsync();

        Assert.Equal(10m, Buns());
    }

    [Fact]
    public async Task Three_burgers_take_three_buns()
    {
        var line = Order(3);

        await _service.DeductForOrderLineAsync(line, default);
        await _db.SaveChangesAsync();

        Assert.Equal(7m, Buns());
    }

    [Fact]
    public async Task A_recipe_with_several_ingredients_takes_each_in_its_quantity()
    {
        _db.MenuItemRecipeLines.Add(new MenuItemRecipeLine { Id = 2, CompanyId = 1, MenuItemId = 1, StockItemId = 2, QuantityPerPortion = 2m, Unit = UnitOfMeasure.Piece });
        _db.WarehouseStocks.Add(new StockRow { Id = 2, CompanyId = 1, WarehouseId = 1, StockItemId = 2, Quantity = 20m, UnitId = 1 });
        _db.SaveChanges();
        var line = Order(2);

        await _service.DeductForOrderLineAsync(line, default);
        await _db.SaveChangesAsync();

        Assert.Equal(8m, Buns());
        Assert.Equal(16m, _db.WarehouseStocks.AsNoTracking().Single(s => s.StockItemId == 2).Quantity);
        Assert.Equal(2, _db.StockMovements.Count());
    }

    [Fact]
    public async Task The_same_line_is_never_deducted_twice()
    {
        var line = Order(1);

        await _service.DeductForOrderLineAsync(line, default);
        await _service.DeductForOrderLineAsync(line, default);
        await _db.SaveChangesAsync();

        Assert.Equal(9m, Buns());
        Assert.Single(_db.StockMovements);
    }

    [Fact]
    public async Task Not_enough_buns_refuses_the_order_and_changes_nothing()
    {
        var line = Order(11);

        var ex = await Assert.ThrowsAsync<BadRequestException>(() => _service.DeductForOrderLineAsync(line, default));

        Assert.Contains("Çörək", ex.Message);
        Assert.Equal(10m, Buns());
        Assert.False(line.IsStockDeducted);
        Assert.Empty(_db.StockMovements);
    }

    [Fact]
    public async Task One_missing_ingredient_stops_the_whole_deduction_so_the_bun_stays_too()
    {
        _db.MenuItemRecipeLines.Add(new MenuItemRecipeLine { Id = 2, CompanyId = 1, MenuItemId = 1, StockItemId = 2, QuantityPerPortion = 1m, Unit = UnitOfMeasure.Piece });
        _db.SaveChanges();   // the meat has no stock row in the warehouse
        var line = Order(1);

        await Assert.ThrowsAsync<BadRequestException>(() => _service.DeductForOrderLineAsync(line, default));

        Assert.Equal(10m, Buns());
        Assert.Empty(_db.StockMovements);
    }

    [Fact]
    public async Task A_menu_item_without_a_recipe_takes_nothing()
    {
        _db.MenuItemRecipeLines.RemoveRange(_db.MenuItemRecipeLines);
        _db.SaveChanges();
        var line = Order(1);

        await _service.DeductForOrderLineAsync(line, default);

        Assert.Equal(10m, Buns());
        Assert.Empty(_db.StockMovements);
    }

    [Fact]
    public async Task Taking_the_burger_off_the_order_gives_the_bun_back_with_a_reversal_movement()
    {
        var line = Order(2);
        await _service.DeductForOrderLineAsync(line, default);
        await _db.SaveChangesAsync();
        Assert.Equal(8m, Buns());

        await _service.RestoreForOrderLineAsync(line, default);
        await _db.SaveChangesAsync();

        Assert.Equal(10m, Buns());
        Assert.False(line.IsStockDeducted);
        Assert.Contains(_db.StockMovements.AsNoTracking(), m => m.Type == StockMovementType.OrderConsumptionReversalIn && m.Quantity == 2m);
    }

    [Fact]
    public async Task A_line_that_never_took_stock_gives_nothing_back()
    {
        var line = Order(2);

        await _service.RestoreForOrderLineAsync(line, default);
        await _db.SaveChangesAsync();

        Assert.Equal(10m, Buns());
        Assert.Empty(_db.StockMovements);
    }

    [Fact]
    public async Task A_sale_return_gives_back_only_the_returned_portions()
    {
        var line = Order(3);
        await _service.DeductForOrderLineAsync(line, default);
        await _db.SaveChangesAsync();
        var order = _db.Orders.AsNoTracking().Single();

        await _service.RestoreForReturnAsync(order, line, 1, "R-1", default);
        await _db.SaveChangesAsync();

        Assert.Equal(8m, Buns());   // 10 - 3 + 1
    }
}
