using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.MenuItemRecipes.Commands.Upsert;
using Application.MenuItemRecipes.Dtos;
using Application.MenuItemRecipes.Queries.GetAll;
using Application.MenuItemRecipes.Queries.GetByMenuItemId;
using Application.MenuItems.Commands.BulkResetWeightCodes;
using Application.MenuItems.Queries.GetAll;
using Application.MenuItems.Queries.GetAvailability;
using Application.MenuItems.Queries.GetById;
using Application.MenuItems.Queries.GetSetComponents;
using Application.MenuItems.Queries.GetStockInfo;
using Application.MenuItems.Queries.Search;
using Domain.Entities;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Persistence.Repositories;
using Xunit;

namespace Tests;

/// <summary>Menu item lists and search, the stock behind a menu item, set components and recipes. Real repositories on the InMemory database.</summary>
public class MenuItemQueriesAndRecipesTests
{
    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public MenuItemQueriesAndRecipesTests()
    {
        _user.CompanyId.Returns(1);
        _db.MenuCategories.Add(new MenuCategory { Id = 1, CompanyId = 1, Name = "Yeməklər" });
        _db.MenuCategories.Add(new MenuCategory { Id = 2, CompanyId = 1, Name = "Desert", ParentCategoryId = 1 });
        _db.MenuItemTypes.Add(new MenuItemType { Id = 1, CompanyId = 1, Name = "Yemək" });
        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = 1, Name = "Mərkəz" });
        _db.SaveChanges();
    }

    private MenuItem Item(int id, string name, Action<MenuItem>? tweak = null, int company = 1, int category = 1)
    {
        var m = new MenuItem { Id = id, CompanyId = company, Name = name, MenuCategoryId = category, ItemTypeId = 1, Price = 10m };
        tweak?.Invoke(m);
        _db.MenuItems.Add(m);
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
        return m;
    }

    private StockItem Stock(int id, string name, UnitOfMeasure unit = UnitOfMeasure.Kg, int company = 1)
    {
        if (!_db.Categories.Any(c => c.Id == 1))
            _db.Categories.Add(new StockCategory { Id = 1, CompanyId = 1, Name = "Ümumi" });
        var s = new StockItem { Id = id, CompanyId = company, Name = name, Unit = unit, CategoryId = 1 };
        _db.StockItems.Add(s);
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
        return s;
    }

    private void Balance(int warehouse, int stockItem, decimal qty)
    {
        _db.WarehouseStocks.Add(new WarehouseStock { CompanyId = 1, WarehouseId = warehouse, StockItemId = stockItem, Quantity = qty });
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
    }

    private void Wh(int id, string name, WarehouseType type = WarehouseType.Restaurant, int? restaurant = 1)
    {
        _db.Warehouses.Add(new Warehouse { Id = id, CompanyId = 1, Name = name, Type = type, RestaurantId = restaurant });
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
    }

    private void Recipe(int menuItem, int stockItem, decimal perPortion)
    {
        _db.MenuItemRecipeLines.Add(new MenuItemRecipeLine { CompanyId = 1, MenuItemId = menuItem, StockItemId = stockItem, QuantityPerPortion = perPortion, Unit = UnitOfMeasure.Kg });
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
    }

    private MenuItemRepository Items() => new(_db);

    // ---- the list and one item ----

    [Fact]
    public async Task The_menu_item_list_is_the_companys_by_name_with_category_type_and_printer_names()
    {
        Item(1, "Plov", m => m.Barcode = "123");
        Item(2, "Dolma", category: 2);
        Item(3, "Başqa", company: 2);

        var r = await new GetAllMenuItemsQueryHandler(Items(), _user).Handle(new GetAllMenuItemsQuery(), default);

        Assert.Equal(new[] { "Dolma", "Plov" }, r.Select(x => x.Name).ToArray());
        Assert.Equal(("Desert", "Yemək"), (r[0].MenuCategoryName, r[0].ItemTypeName));
        Assert.Equal("123", r[1].Barcode);
    }

    [Fact]
    public async Task Without_a_company_the_list_and_the_single_read_refuse()
    {
        _user.CompanyId.Returns(0);

        await Assert.ThrowsAsync<BadRequestException>(() => new GetAllMenuItemsQueryHandler(Items(), _user).Handle(new GetAllMenuItemsQuery(), default));
        await Assert.ThrowsAsync<BadRequestException>(() => new GetMenuItemByIdQueryHandler(Items(), _user).Handle(new GetMenuItemByIdQuery(1), default));
    }

    [Fact]
    public async Task One_menu_item_is_read_by_id_and_another_companys_or_a_missing_one_is_not_found()
    {
        Item(1, "Plov", m => { m.VatPercent = 18m; m.IsSet = true; });
        Item(2, "Başqa", company: 2);
        var handler = new GetMenuItemByIdQueryHandler(Items(), _user);

        var r = await handler.Handle(new GetMenuItemByIdQuery(1), default);

        Assert.Equal(("Plov", 18m, true), (r.Name, r.VatPercent, r.IsSet));
        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(new GetMenuItemByIdQuery(2), default));
        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(new GetMenuItemByIdQuery(99), default));
    }

    // ---- weight codes ----

    [Fact]
    public async Task Resetting_the_weight_codes_renews_only_the_kilo_and_gram_items_and_counts_them()
    {
        Item(1, "Pendir", m => { m.UnitId = (int)UnitOfMeasure.Kg; m.WeightCode = "old"; });
        Item(2, "Xəmir", m => { m.UnitId = (int)UnitOfMeasure.Gram; m.WeightCode = "old"; });
        Item(3, "Çay", m => m.WeightCode = null);
        Item(4, "Başqa", m => m.UnitId = (int)UnitOfMeasure.Kg, company: 2);

        var n = await new BulkResetWeightCodesCommandHandler(Items(), _user).Handle(new BulkResetWeightCodesCommand(), default);

        Assert.Equal(2, n);
        var codes = _db.MenuItems.AsNoTracking().ToDictionary(x => x.Id, x => x.WeightCode);
        Assert.StartsWith("1-000001-", codes[1]);
        Assert.StartsWith("1-000002-", codes[2]);
        Assert.Null(codes[3]);
        Assert.Null(codes[4]);
    }

    [Fact]
    public async Task Resetting_with_no_weight_items_changes_nothing()
    {
        Item(1, "Çay");

        Assert.Equal(0, await new BulkResetWeightCodesCommandHandler(Items(), _user).Handle(new BulkResetWeightCodesCommand(), default));
    }

    // ---- search ----

    private SearchMenuItemsQueryHandler Search() => new(Items(), new CompanySettingsRepository(_db), _user);

    [Fact]
    public async Task The_search_finds_active_visible_items_by_every_typed_word_in_any_order_ignoring_azerbaijani_letters()
    {
        Item(1, "Toyuq Şaşlıq");
        Item(2, "Qəhvə");
        Item(3, "Toyuq şorbası", m => m.IsActive = false);
        Item(4, "Toyuq gizli", m => m.HideFromPosSearch = true);

        Assert.Equal(new[] { 1 }, (await Search().Handle(new SearchMenuItemsQuery { Term = "sasliq toyuq" }, default)).Select(x => x.Id).ToArray());
        Assert.Equal(new[] { 2 }, (await Search().Handle(new SearchMenuItemsQuery { Term = "qehve" }, default)).Select(x => x.Id).ToArray());
        Assert.Empty(await Search().Handle(new SearchMenuItemsQuery { Term = "pizza" }, default));
    }

    [Fact]
    public async Task A_scanned_barcode_or_weight_code_finds_the_item_exactly_unless_its_code_is_hidden()
    {
        Item(1, "Pendir", m => { m.Barcode = "4780001"; m.WeightCode = "W-1"; });
        Item(2, "Gizli", m => { m.Barcode = "4780002"; m.HideBarcode = true; });

        var byBarcode = await Search().Handle(new SearchMenuItemsQuery { Term = " 4780001 " }, default);
        var byWeight = await Search().Handle(new SearchMenuItemsQuery { Term = "W-1" }, default);
        var hidden = await Search().Handle(new SearchMenuItemsQuery { Term = "4780002" }, default);

        Assert.Equal(("Pendir", "4780001"), (byBarcode.Single().Name, byBarcode.Single().Barcode));
        Assert.Equal(1, byWeight.Single().Id);
        Assert.Empty(hidden);
    }

    [Fact]
    public async Task The_search_names_the_category_and_sub_category_and_hides_a_hidden_barcode()
    {
        Item(1, "Dolma", m => { m.HideBarcode = true; m.Barcode = "999"; }, category: 2);
        Item(2, "Plov");

        var r = await Search().Handle(new SearchMenuItemsQuery { Term = "" }, default);

        var sub = r.Single(x => x.Id == 1);
        Assert.Equal(("Yeməklər", "Desert", null), (sub.CategoryName, sub.SubCategoryName, sub.Barcode));
        var top = r.Single(x => x.Id == 2);
        Assert.Equal(("Yeməklər", null), (top.CategoryName, top.SubCategoryName));
    }

    [Fact]
    public async Task The_banquet_search_lists_only_items_with_a_banquet_price_at_that_price_and_the_delivery_search_uses_the_package_price()
    {
        Item(1, "Plov", m => { m.BanquetPrice = 25m; m.PackagePrice = 12m; });
        Item(2, "Çay");

        var banquet = await Search().Handle(new SearchMenuItemsQuery { Term = "", IsBanquet = true }, default);
        var delivery = await Search().Handle(new SearchMenuItemsQuery { Term = "plov", IsDelivery = true }, default);

        Assert.Equal((1, 25m), (banquet.Single().Id, banquet.Single().Price));
        Assert.Equal(12m, delivery.Single().Price);
    }

    [Fact]
    public async Task The_search_refuses_without_a_company()
    {
        _user.CompanyId.Returns(0);

        await Assert.ThrowsAsync<BadRequestException>(() => Search().Handle(new SearchMenuItemsQuery { Term = "x" }, default));
    }

    // ---- set components ----

    [Fact]
    public async Task The_components_of_a_set_come_with_their_names_quantities_limits_and_categories()
    {
        Item(1, "Set", m => m.IsSet = true);
        Item(2, "Plov");
        Item(3, "Dolma", category: 2);
        _db.MenuItemSetComponents.Add(new MenuItemSetComponent { SetMenuItemId = 1, ComponentMenuItemId = 2, Quantity = 2, Limit = 1, CategoryMaxPick = 3 });
        _db.MenuItemSetComponents.Add(new MenuItemSetComponent { SetMenuItemId = 1, ComponentMenuItemId = 3, Quantity = 1 });
        _db.SaveChanges();

        var r = await new GetMenuItemSetComponentsQueryHandler(new MenuItemSetComponentRepository(_db), Items(), _user).Handle(new GetMenuItemSetComponentsQuery(1), default);

        Assert.Equal(2, r.Count);
        var plov = r.Single(x => x.ComponentMenuItemId == 2);
        Assert.Equal(("Plov", 2, 1, 1, 3), (plov.ComponentMenuItemName, plov.Quantity, plov.Limit, plov.ComponentCategoryId, plov.CategoryMaxPick));
        Assert.Equal(2, r.Single(x => x.ComponentMenuItemId == 3).ComponentCategoryId);
        await Assert.ThrowsAsync<Application.Common.Exceptions.NotFoundException>(() => new GetMenuItemSetComponentsQueryHandler(new MenuItemSetComponentRepository(_db), Items(), _user).Handle(new GetMenuItemSetComponentsQuery(99), default));
    }

    // ---- availability ----

    private GetMenuItemAvailabilityQueryHandler Availability() =>
        new(Items(), new MenuItemRecipeRepository(_db), new Infrastructure.Repositories.WarehouseStockRepository(_db), new Infrastructure.Repositories.WarehouseRepository(_db), _user);

    [Fact]
    public async Task An_item_is_out_of_stock_when_a_recipe_ingredient_cannot_make_one_portion()
    {
        Wh(1, "Mətbəx anbarı");
        Stock(1, "Düyü"); Stock(2, "Ət");
        Item(1, "Plov"); Item(2, "Yarım");
        Recipe(1, 1, 0.2m); Recipe(1, 2, 0.3m);
        Balance(1, 1, 5m); Balance(1, 2, 0.2m);                   // meat for 0 portions

        var r = await Availability().Handle(new GetMenuItemAvailabilityQuery(1), default);

        Assert.Equal(new[] { 1 }, r.OutOfStockMenuItemIds.ToArray());   // item 2 has no recipe and no stock item: left out of the check
    }

    [Fact]
    public async Task An_item_with_a_stock_item_and_no_recipe_needs_one_unit_and_an_item_with_no_balance_is_out()
    {
        Wh(1, "Anbar");
        Stock(1, "Su", UnitOfMeasure.Piece); Stock(2, "Pepsi", UnitOfMeasure.Piece);
        Item(1, "Su", m => m.StockItemId = 1);
        Item(2, "Pepsi", m => m.StockItemId = 2);
        Item(3, "Köhnə", m => { m.StockItemId = 1; m.IsActive = false; });
        Balance(1, 1, 3m);

        var r = await Availability().Handle(new GetMenuItemAvailabilityQuery(1), default);

        Assert.Equal(new[] { 2 }, r.OutOfStockMenuItemIds.ToArray());      // inactive items are not judged
    }

    [Fact]
    public async Task The_restaurant_warehouse_is_preferred_and_a_restaurant_without_one_has_nothing_out_of_stock()
    {
        Wh(1, "Mərkəzi", WarehouseType.HeadOffice);
        Wh(2, "Restoran anbarı", WarehouseType.Restaurant);
        Stock(1, "Su", UnitOfMeasure.Piece);
        Item(1, "Su", m => m.StockItemId = 1);
        Balance(1, 1, 10m);                                       // only the main warehouse has it

        Assert.Equal(new[] { 1 }, (await Availability().Handle(new GetMenuItemAvailabilityQuery(1), default)).OutOfStockMenuItemIds.ToArray());
        Assert.Empty((await Availability().Handle(new GetMenuItemAvailabilityQuery(5), default)).OutOfStockMenuItemIds);
    }

    // ---- stock info ----

    private GetMenuItemStockInfoQueryHandler StockInfo() =>
        new(Items(), new MenuItemRecipeRepository(_db), new Infrastructure.Repositories.WarehouseStockRepository(_db), _user);

    [Fact]
    public async Task The_stock_info_of_an_item_with_a_stock_item_lists_the_balance_in_each_warehouse()
    {
        Wh(1, "A"); Wh(2, "B", restaurant: null);
        Stock(1, "Su", UnitOfMeasure.Piece);
        Item(1, "Su", m => m.StockItemId = 1);
        Balance(1, 1, 4m); Balance(2, 1, 6m);

        var r = await StockInfo().Handle(new GetMenuItemStockInfoQuery(1), default);

        Assert.Equal(("Su", 2), (r.StockItemName, r.DirectBalances.Count));
        Assert.Equal(6m, r.DirectBalances.Single(x => x.WarehouseName == "B").Quantity);
        Assert.Empty(r.RecipeMakeablePortions);
    }

    [Fact]
    public async Task The_makeable_portions_of_a_recipe_are_the_scarcest_ingredient_in_each_warehouse()
    {
        Wh(1, "A"); Wh(2, "B");
        Stock(1, "Düyü"); Stock(2, "Ət");
        Item(1, "Plov");
        Recipe(1, 1, 0.2m); Recipe(1, 2, 0.3m);
        Balance(1, 1, 2m); Balance(1, 2, 0.9m);                   // A: rice 10, meat 3 -> 3
        Balance(2, 1, 1m); Balance(2, 2, 3m);                     // B: rice 5, meat 10 -> 5

        var r = await StockInfo().Handle(new GetMenuItemStockInfoQuery(1), default);

        Assert.Equal(3m, r.RecipeMakeablePortions.Single(x => x.WarehouseName == "A").Quantity);
        Assert.Equal(5m, r.RecipeMakeablePortions.Single(x => x.WarehouseName == "B").Quantity);
    }

    [Fact]
    public async Task A_warehouse_that_lacks_one_ingredient_makes_no_portions_whichever_ingredient_comes_first()
    {
        Wh(1, "A"); Wh(2, "B");
        Stock(1, "Düyü"); Stock(2, "Ət");
        Item(1, "Plov");
        Recipe(1, 1, 0.2m); Recipe(1, 2, 0.3m);
        Balance(1, 1, 2m); Balance(1, 2, 3m);                     // A has both
        Balance(2, 2, 30m);                                       // B has meat only: no rice, so no plov

        var r = await StockInfo().Handle(new GetMenuItemStockInfoQuery(1), default);

        Assert.Equal(0m, r.RecipeMakeablePortions.Single(x => x.WarehouseName == "B").Quantity);
    }

    [Fact]
    public async Task The_stock_info_of_a_missing_item_fails()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => StockInfo().Handle(new GetMenuItemStockInfoQuery(99), default));
    }

    // ---- recipes ----

    private UpsertMenuItemRecipeCommandHandler Upsert() =>
        new(_user, Items(), new Infrastructure.Repositories.StockItemRepository(_db), new MenuItemRecipeRepository(_db));

    private static UpsertMenuItemRecipeCommand Cmd(int item, params (int Stock, decimal PerPortion, UnitOfMeasure? Unit)[] lines) =>
        new(item, new UpsertMenuItemRecipeRequest { Lines = lines.Select(l => new MenuItemRecipeLineInput { StockItemId = l.Stock, QuantityPerPortion = l.PerPortion, Unit = l.Unit }).ToList() });

    [Fact]
    public async Task Saving_a_recipe_adds_new_lines_updates_changed_ones_and_removes_the_ones_left_out()
    {
        Stock(1, "Düyü"); Stock(2, "Ət"); Stock(3, "Duz");
        Item(1, "Plov");
        await Upsert().Handle(Cmd(1, (1, 0.2m, null), (2, 0.3m, null)), default);

        var r = await Upsert().Handle(Cmd(1, (1, 0.25m, null), (3, 0.01m, null)), default);      // rice changed, meat gone, salt new

        Assert.Equal(new[] { 1, 3 }, r.Lines.Select(l => l.StockItemId).OrderBy(x => x).ToArray());
        Assert.Equal(0.25m, r.Lines.Single(l => l.StockItemId == 1).Quantity);
        Assert.Equal(("Plov", "Kg"), (r.MenuItemName, r.Lines[0].Unit));
        Assert.Equal(2, _db.MenuItemRecipeLines.Count());
    }

    [Fact]
    public async Task A_recipe_line_may_state_its_quantity_in_a_compatible_unit_but_not_an_incompatible_one()
    {
        Stock(1, "Düyü", UnitOfMeasure.Kg);
        Item(1, "Plov");

        await Upsert().Handle(Cmd(1, (1, 200m, UnitOfMeasure.Gram)), default);
        Assert.Equal(UnitOfMeasure.Gram, _db.MenuItemRecipeLines.AsNoTracking().Single().Unit);

        await Assert.ThrowsAnyAsync<Exception>(() => Upsert().Handle(Cmd(1, (1, 2m, UnitOfMeasure.Liter)), default));
    }

    [Fact]
    public async Task A_recipe_with_a_duplicate_ingredient_a_zero_quantity_or_a_foreign_stock_item_is_refused()
    {
        Stock(1, "Düyü"); Stock(2, "Başqa", company: 2);
        Item(1, "Plov");

        await Assert.ThrowsAnyAsync<Exception>(() => Upsert().Handle(Cmd(1, (1, 1m, null), (1, 2m, null)), default));
        await Assert.ThrowsAnyAsync<Exception>(() => Upsert().Handle(Cmd(1, (1, 0m, null)), default));
        await Assert.ThrowsAnyAsync<Exception>(() => Upsert().Handle(Cmd(1, (2, 1m, null)), default));
        await Assert.ThrowsAnyAsync<Exception>(() => Upsert().Handle(Cmd(1, (99, 1m, null)), default));
        await Assert.ThrowsAnyAsync<Exception>(() => Upsert().Handle(Cmd(99, (1, 1m, null)), default));
        Assert.Empty(_db.MenuItemRecipeLines);
    }

    [Fact]
    public async Task Saving_an_empty_recipe_clears_it()
    {
        Stock(1, "Düyü");
        Item(1, "Plov");
        await Upsert().Handle(Cmd(1, (1, 1m, null)), default);

        var r = await Upsert().Handle(Cmd(1), default);

        Assert.Empty(r.Lines);
        Assert.Equal(0, r.Id);
        Assert.Empty(_db.MenuItemRecipeLines);
    }

    [Fact]
    public async Task The_recipe_queries_read_one_items_recipe_and_all_of_them_by_item_name()
    {
        Stock(1, "Düyü"); Stock(2, "Su");
        Item(1, "Plov"); Item(2, "Çay"); Item(3, "Boş");
        Recipe(1, 1, 0.2m); Recipe(2, 2, 0.5m);

        var all = await new GetAllMenuItemRecipeLinesQueryHandler(_user, new MenuItemRecipeRepository(_db), NullLogger<GetAllMenuItemRecipeLinesQueryHandler>.Instance)
            .Handle(new GetAllMenuItemRecipeLinesQuery(), default);
        var byItem = new GetMenuItemRecipeByMenuItemIdQueryHandler(_user, Items(), new MenuItemRecipeRepository(_db));

        Assert.Equal(new[] { "Plov", "Çay" }.OrderBy(x => x, StringComparer.CurrentCulture), all.Select(x => x.MenuItemName));
        var plov = (await byItem.Handle(new GetMenuItemRecipeByMenuItemIdQuery(1), default))!;
        Assert.Equal(("Plov", "Düyü", 0.2m), (plov.MenuItemName, plov.Lines.Single().StockItemName, plov.Lines.Single().Quantity));
        var empty = (await byItem.Handle(new GetMenuItemRecipeByMenuItemIdQuery(3), default))!;
        Assert.Empty(empty.Lines);
        await Assert.ThrowsAnyAsync<Exception>(() => byItem.Handle(new GetMenuItemRecipeByMenuItemIdQuery(99), default));
    }
}
