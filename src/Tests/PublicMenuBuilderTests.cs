using Application.Common.Interfaces.Abstracts.Repositories;
using Application.PublicMenu.Dtos;
using Application.PublicMenu.Services;
using Domain.Entities;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>What a guest sees on the QR menu: which products show, the content hash, and which are out of stock.</summary>
public class PublicMenuBuilderTests
{
    private readonly IMenuItemRepository _items = Substitute.For<IMenuItemRepository>();
    private readonly IMenuItemRecipeRepository _recipes = Substitute.For<IMenuItemRecipeRepository>();
    private readonly IWarehouseRepository _warehouses = Substitute.For<IWarehouseRepository>();
    private readonly IWarehouseStockRepository _stock = Substitute.For<IWarehouseStockRepository>();
    private readonly PublicMenuBuilder _builder;

    public PublicMenuBuilderTests()
    {
        _builder = new PublicMenuBuilder(_items, _recipes, _warehouses, _stock);
        _recipes.GetAllAsync(1, Arg.Any<CancellationToken>()).Returns(new List<MenuItemRecipeLine>());
    }

    private static MenuCategory Cat(int id, string name, bool active = true) => new() { Id = id, Name = name, IsActive = active };

    private static MenuItem Item(int id, string name, MenuCategory cat, decimal price = 5m, bool active = true, bool hidden = false, int? stockItem = null)
        => new() { Id = id, Name = name, MenuCategory = cat, MenuCategoryId = cat.Id, Price = price, IsActive = active, HideFromPosSearch = hidden, StockItemId = stockItem, CompanyId = 1 };

    // ---- categories ----

    [Fact]
    public async Task Active_visible_products_of_active_categories_are_grouped_and_sorted_by_name()
    {
        var drinks = Cat(1, "Drinks");
        var food = Cat(2, "Food");
        var off = Cat(3, "Off", active: false);
        _items.GetAllAsync(1, Arg.Any<CancellationToken>()).Returns(new List<MenuItem>
        {
            Item(1, "Tea", drinks), Item(2, "Cola", drinks), Item(3, "Soup", food),
            Item(4, "Old", drinks, active: false), Item(5, "Secret", drinks, hidden: true), Item(6, "Hidden cat", off),
        });

        var result = await _builder.BuildCategoriesAsync(1, default);

        Assert.Equal(new[] { "Drinks", "Food" }, result.Select(c => c.Name));
        Assert.Equal(new[] { "Cola", "Tea" }, result[0].Items.Select(i => i.Name));
        Assert.All(result.SelectMany(c => c.Items), i => Assert.True(i.IsAvailable));
    }

    [Fact]
    public async Task A_category_without_any_visible_product_is_left_out()
    {
        var empty = Cat(1, "Empty");
        _items.GetAllAsync(1, Arg.Any<CancellationToken>()).Returns(new List<MenuItem> { Item(1, "Hidden", empty, hidden: true) });

        Assert.Empty(await _builder.BuildCategoriesAsync(1, default));
    }

    // ---- hash ----

    [Fact]
    public async Task The_hash_changes_with_a_price_but_not_with_stock_availability()
    {
        var cat = Cat(1, "Food");
        _items.GetAllAsync(1, Arg.Any<CancellationToken>()).Returns(new List<MenuItem> { Item(1, "Soup", cat, price: 5m) });
        var before = _builder.ComputeHash(await _builder.BuildCategoriesAsync(1, default));
        Assert.Equal(before, _builder.ComputeHash(await _builder.BuildCategoriesAsync(1, default)));

        _items.GetAllAsync(1, Arg.Any<CancellationToken>()).Returns(new List<MenuItem> { Item(1, "Soup", cat, price: 6m) });
        Assert.NotEqual(before, _builder.ComputeHash(await _builder.BuildCategoriesAsync(1, default)));
    }

    // ---- out of stock ----

    private void Setup(List<MenuItem> items, List<MenuItemRecipeLine> recipes, params (int stockItem, decimal qty)[] balances)
    {
        _warehouses.GetByRestaurantIdAsync(5, Arg.Any<CancellationToken>()).Returns(new List<Warehouse>
        {
            new() { Id = 10, CompanyId = 1, Type = WarehouseType.Restaurant },
        });
        _items.GetAllAsync(1, Arg.Any<CancellationToken>()).Returns(items);
        _recipes.GetAllAsync(1, Arg.Any<CancellationToken>()).Returns(recipes);
        _stock.SearchAsync(1, 10, null, null, Arg.Any<CancellationToken>())
            .Returns(balances.Select(b => new WarehouseStock { StockItemId = b.stockItem, Quantity = b.qty }).ToList());
    }

    [Fact]
    public async Task A_product_with_a_recipe_is_out_when_any_ingredient_cannot_make_one_portion()
    {
        var cat = Cat(1, "Food");
        Setup(new() { Item(1, "Burger", cat) },
            new() { new() { MenuItemId = 1, StockItemId = 100, QuantityPerPortion = 1 }, new() { MenuItemId = 1, StockItemId = 101, QuantityPerPortion = 0.2m } },
            (100, 10m), (101, 0.15m));

        Assert.Contains(1, await _builder.GetOutOfStockMenuItemIdsAsync(1, 5, default));
    }

    [Fact]
    public async Task A_product_is_available_while_every_ingredient_covers_a_portion()
    {
        var cat = Cat(1, "Food");
        Setup(new() { Item(1, "Burger", cat) },
            new() { new() { MenuItemId = 1, StockItemId = 100, QuantityPerPortion = 1 }, new() { MenuItemId = 1, StockItemId = 101, QuantityPerPortion = 0.2m } },
            (100, 10m), (101, 0.2m));

        Assert.Empty(await _builder.GetOutOfStockMenuItemIdsAsync(1, 5, default));
    }

    [Fact]
    public async Task A_product_without_a_recipe_uses_its_own_stock_item_and_one_without_any_link_is_never_out()
    {
        var cat = Cat(1, "Drinks");
        Setup(new() { Item(1, "Cola", cat, stockItem: 200), Item(2, "Water", cat, stockItem: 201), Item(3, "Tea", cat) },
            new(), (200, 0m), (201, 5m));

        var out_ = await _builder.GetOutOfStockMenuItemIdsAsync(1, 5, default);

        Assert.Equal(new[] { 1 }, out_);
    }

    [Fact]
    public async Task An_ingredient_with_no_balance_row_counts_as_none_and_inactive_products_are_ignored()
    {
        var cat = Cat(1, "Food");
        Setup(new() { Item(1, "Burger", cat), Item(2, "Retired", cat, active: false, stockItem: 300) },
            new() { new() { MenuItemId = 1, StockItemId = 100, QuantityPerPortion = 1 } });

        Assert.Equal(new[] { 1 }, await _builder.GetOutOfStockMenuItemIdsAsync(1, 5, default));
    }

    [Fact]
    public async Task A_branch_without_a_warehouse_has_nothing_out_of_stock_and_a_restaurant_warehouse_is_preferred()
    {
        _warehouses.GetByRestaurantIdAsync(5, Arg.Any<CancellationToken>()).Returns(new List<Warehouse>());
        Assert.Empty(await _builder.GetOutOfStockMenuItemIdsAsync(1, 5, default));

        _warehouses.GetByRestaurantIdAsync(5, Arg.Any<CancellationToken>()).Returns(new List<Warehouse>
        {
            new() { Id = 9, CompanyId = 1, Type = WarehouseType.HeadOffice },
            new() { Id = 10, CompanyId = 1, Type = WarehouseType.Restaurant },
            new() { Id = 11, CompanyId = 2, Type = WarehouseType.Restaurant },     // another company's
        });
        _stock.SearchAsync(1, 10, null, null, Arg.Any<CancellationToken>()).Returns(new List<WarehouseStock>());
        _items.GetAllAsync(1, Arg.Any<CancellationToken>()).Returns(new List<MenuItem>());

        await _builder.GetOutOfStockMenuItemIdsAsync(1, 5, default);

        await _stock.Received(1).SearchAsync(1, 10, null, null, Arg.Any<CancellationToken>());
    }
}
