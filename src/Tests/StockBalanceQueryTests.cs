using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.WarehouseStock.Queries.GetPosBalances;
using Application.WarehouseStock.Queries.GetStockBalanceCards;
using Application.WarehouseStock.Queries.GetWarehouseDocumentCards;
using Application.WarehouseStock.Queries.SearchBalances;
using Domain.Entities;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using StockRow = Domain.Entities.WarehouseAndStock.WarehouseStock;

namespace Tests;

/// <summary>
/// The stock-balance screens: the balance list with its value and level, the POS view of the branch warehouse, and the cards. Real
/// repositories on the InMemory database - the question is always "whose stock, and what is it worth".
/// </summary>
public class StockBalanceQueryTests
{
    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public StockBalanceQueryTests()
    {
        _user.CompanyId.Returns(1);
        _db.Warehouses.Add(new Warehouse { Id = 1, CompanyId = 1, RestaurantId = 1, Name = "Mətbəx", Type = WarehouseType.Restaurant });
        _db.Warehouses.Add(new Warehouse { Id = 2, CompanyId = 1, RestaurantId = 1, Name = "Mərkəzi", Type = WarehouseType.HeadOffice });
        _db.Warehouses.Add(new Warehouse { Id = 3, CompanyId = 2, RestaurantId = 9, Name = "Yad anbar", Type = WarehouseType.Restaurant });
        _db.Warehouses.Add(new Warehouse { Id = 4, CompanyId = 1, RestaurantId = 5, Name = "Bağlı", Type = WarehouseType.HeadOffice, IsActive = false });
        Item(1, "Un", cost: 2m, minimum: 10m);
        Item(2, "Şəkər", cost: 3m, minimum: 0m);
        Item(3, "Yad mal", cost: 1m, companyId: 2);
        Item(4, "Mal", cost: 4m, minimum: 5m);
        _db.SaveChanges();
    }

    private void Item(int id, string name, decimal cost, decimal minimum = 0, int companyId = 1, bool active = true, decimal? average = null)
        => _db.StockItems.Add(new StockItem
        {
            Id = id, CompanyId = companyId, Name = name, Unit = UnitOfMeasure.Kg, MinimumStock = minimum, IsActive = active,
            AverageCostAzn = average ?? cost, LastPurchasePriceAzn = cost,
        });

    private void Balance(int id, int warehouse, int item, decimal quantity, int companyId = 1)
    {
        _db.WarehouseStocks.Add(new StockRow { Id = id, CompanyId = companyId, WarehouseId = warehouse, StockItemId = item, Quantity = quantity, UnitId = (int)UnitOfMeasure.Kg });
        _db.SaveChanges();
    }

    private SearchWarehouseStockBalancesQueryHandler Search() =>
        new(new WarehouseStockRepository(_db), _user, NullLogger<SearchWarehouseStockBalancesQueryHandler>.Instance, new StockItemRepository(_db));

    // ---- the balance list ----

    [Fact]
    public async Task A_company_user_sees_only_their_companys_balances_whatever_company_the_request_names()
    {
        Balance(1, 1, 1, 5m);
        Balance(2, 3, 3, 8m, companyId: 2);
        _user.IsSuperAdmin.Returns(false);

        var rows = (await Search().Handle(new SearchWarehouseStockBalancesQuery(2, null, null, null), default)).Data!;

        Assert.Equal(new[] { 1 }, rows.Select(r => r.Id).ToArray());
    }

    [Fact]
    public async Task The_super_admin_sees_the_company_they_name()
    {
        Balance(1, 1, 1, 5m);
        Balance(2, 3, 3, 8m, companyId: 2);
        _user.IsSuperAdmin.Returns(true);

        var rows = (await Search().Handle(new SearchWarehouseStockBalancesQuery(2, null, null, null), default)).Data!;

        Assert.Equal(new[] { 2 }, rows.Select(r => r.Id).ToArray());
    }

    [Fact]
    public async Task Each_row_carries_its_unit_cost_value_minimum_and_level()
    {
        Balance(1, 1, 1, 4m);       // Un: cost 2, minimum 10; 4 + 3 in the other warehouse = 7 -> below the minimum
        Balance(2, 2, 1, 3m);
        Balance(3, 1, 2, 7.333m);   // Şəkər: no minimum

        var rows = (await Search().Handle(new SearchWarehouseStockBalancesQuery(1, null, null, null), default)).Data!;
        var flour = rows.Single(r => r.Id == 1);
        var sugar = rows.Single(r => r.Id == 3);

        Assert.Equal(("kq", 2m, 8m, 10m, 7m, "Critical"), (flour.UnitName, flour.UnitCostAzn, flour.ValueAzn, flour.MinimumStock, flour.TotalQuantity, flour.Level));
        Assert.Equal((22.00m, "Enough"), (sugar.ValueAzn, sugar.Level));          // 7.333 x 3 = 21.999, rounded to 2 places
    }

    [Fact]
    public async Task The_level_follows_the_total_over_all_warehouses_not_the_one_row()
    {
        Balance(1, 1, 4, 3m);       // minimum 5: the one row is below it ...
        Balance(2, 2, 4, 3m);       // ... but the company holds 6, which is only "Low" (under 1.5 x minimum)

        var rows = (await Search().Handle(new SearchWarehouseStockBalancesQuery(1, null, null, null), default)).Data!;

        Assert.All(rows, r => Assert.Equal((6m, "Low"), (r.TotalQuantity, r.Level)));
    }

    [Fact]
    public async Task The_list_can_be_narrowed_by_warehouse_item_and_text_and_is_ordered_by_warehouse_then_item()
    {
        Balance(1, 2, 1, 1m);
        Balance(2, 1, 2, 1m);
        Balance(3, 1, 1, 1m);

        var all = (await Search().Handle(new SearchWarehouseStockBalancesQuery(1, null, null, null), default)).Data!;
        var oneWarehouse = (await Search().Handle(new SearchWarehouseStockBalancesQuery(1, 2, null, null), default)).Data!;
        var oneItem = (await Search().Handle(new SearchWarehouseStockBalancesQuery(1, null, 2, null), default)).Data!;
        var text = (await Search().Handle(new SearchWarehouseStockBalancesQuery(1, null, null, "  MƏTBƏX "), default)).Data!;

        Assert.Equal(1, all[0].Id);                                                  // Mərkəzi comes before Mətbəx
        Assert.Equal(new[] { 2, 3 }, all.Skip(1).Select(r => r.Id).OrderBy(x => x).ToArray());
        Assert.Equal(new[] { 1 }, oneWarehouse.Select(r => r.Id).ToArray());
        Assert.Equal(new[] { 2 }, oneItem.Select(r => r.Id).ToArray());
        Assert.Equal(new[] { 2, 3 }, text.Select(r => r.Id).OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task An_empty_company_gets_an_empty_list_not_an_error()
    {
        var response = await Search().Handle(new SearchWarehouseStockBalancesQuery(1, null, null, null), default);

        Assert.True(response.Success);
        Assert.Empty(response.Data!);
    }

    // ---- the POS view ----

    private GetPosWarehouseStockBalancesQueryHandler Pos() => new(new WarehouseRepository(_db), new WarehouseStockRepository(_db), _user);

    [Fact]
    public async Task The_pos_shows_the_balances_of_the_branchs_restaurant_warehouse_only()
    {
        Balance(1, 1, 1, 5m);       // the restaurant warehouse
        Balance(2, 2, 2, 9m);       // the central warehouse of the same branch

        var rows = (await Pos().Handle(new GetPosWarehouseStockBalancesQuery(1, null), default)).Data!;

        Assert.Equal(new[] { 1 }, rows.Select(r => r.Id).ToArray());
    }

    [Fact]
    public async Task Without_a_restaurant_warehouse_the_pos_falls_back_to_any_warehouse_of_the_branch()
    {
        _db.Warehouses.Remove(_db.Warehouses.Single(w => w.Id == 1));
        _db.SaveChanges();
        Balance(1, 2, 2, 9m);

        var rows = (await Pos().Handle(new GetPosWarehouseStockBalancesQuery(1, null), default)).Data!;

        Assert.Equal(new[] { 1 }, rows.Select(r => r.Id).ToArray());
    }

    [Fact]
    public async Task A_branch_without_a_warehouse_or_of_another_company_is_refused()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Pos().Handle(new GetPosWarehouseStockBalancesQuery(404, null), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Pos().Handle(new GetPosWarehouseStockBalancesQuery(9, null), default));   // branch 9 belongs to company 2
    }

    [Fact]
    public async Task The_pos_list_can_be_searched_by_item_name()
    {
        Balance(1, 1, 1, 5m);
        Balance(2, 1, 2, 5m);

        var rows = (await Pos().Handle(new GetPosWarehouseStockBalancesQuery(1, "şək"), default)).Data!;

        Assert.Equal(new[] { 2 }, rows.Select(r => r.Id).ToArray());
    }

    // ---- the balance cards ----

    private Task<Application.WarehouseStock.Dtos.Response.StockBalanceCards> Cards() =>
        new GetStockBalanceCardsQueryHandler(new WarehouseStockRepository(_db), _user).Handle(new GetStockBalanceCardsQuery(), default);

    [Fact]
    public async Task The_cards_add_up_the_value_the_quantity_the_products_and_the_active_warehouses_of_the_company()
    {
        Balance(1, 1, 1, 4m);       // 4 x 2 = 8
        Balance(2, 2, 2, 7m);       // 7 x 3 = 21
        Balance(3, 1, 4, 0m);       // empty: not a product on hand
        Balance(4, 3, 3, 100m, companyId: 2);

        var cards = await Cards();

        Assert.Equal((29m, 11m, 2, 2), (cards.TotalValueAzn, cards.TotalQuantity, cards.ProductCount, cards.ActiveWarehouses));
    }

    [Fact]
    public async Task The_cards_count_critical_and_low_items_by_their_total_even_for_an_item_no_warehouse_holds()
    {
        Balance(1, 1, 1, 4m);       // Un: minimum 10, total 4          -> critical
        Balance(2, 1, 4, 6m);       // Mal: minimum 5, total 6 (< 7.5)  -> low
        // Item 5 has a minimum and no balance at all: it is critical too.
        Item(5, "Boş", cost: 1m, minimum: 3m);
        Item(6, "Passiv", cost: 1m, minimum: 3m, active: false);   // inactive items are ignored
        _db.SaveChanges();

        var cards = await Cards();

        Assert.Equal((2, 1), (cards.CriticalCount, cards.LowCount));
    }

    [Fact]
    public async Task The_value_uses_the_average_cost_and_falls_back_to_the_last_purchase_price()
    {
        Item(7, "Orta", cost: 5m, average: 2m);                           // average 2 wins over the last price 5
        _db.StockItems.Add(new StockItem { Id = 8, CompanyId = 1, Name = "Son", Unit = UnitOfMeasure.Kg, AverageCostAzn = null, LastPurchasePriceAzn = 6m });
        _db.StockItems.Add(new StockItem { Id = 9, CompanyId = 1, Name = "Qiymətsiz", Unit = UnitOfMeasure.Kg });
        _db.SaveChanges();
        Balance(1, 1, 7, 10m);      // 20
        Balance(2, 1, 8, 10m);      // 60
        Balance(3, 1, 9, 10m);      // no price: 0

        var cards = await Cards();

        Assert.Equal(80m, cards.TotalValueAzn);
    }

    // ---- the document cards ----

    [Fact]
    public async Task The_document_cards_count_by_status_and_add_up_what_was_received()
    {
        _db.WarehouseStockDocuments.Add(new WarehouseStockDocument
        {
            Id = 1, CompanyId = 1, WarehouseId = 1, DocumentNo = "D1", Status = WarehouseStockDocumentStatus.Approved,
            Lines = { new WarehouseStockLine { CompanyId = 1, StockItemId = 1, Quantity = 5m }, new WarehouseStockLine { CompanyId = 1, StockItemId = 2, Quantity = 2m } },
        });
        _db.WarehouseStockDocuments.Add(new WarehouseStockDocument
        {
            Id = 2, CompanyId = 1, WarehouseId = 1, DocumentNo = "D2", Status = WarehouseStockDocumentStatus.Approved,
            Lines = { new WarehouseStockLine { CompanyId = 1, StockItemId = 1, Quantity = 3m } },
        });
        _db.WarehouseStockDocuments.Add(new WarehouseStockDocument
        {
            Id = 3, CompanyId = 1, WarehouseId = 1, DocumentNo = "D3", Status = WarehouseStockDocumentStatus.Draft,
            Lines = { new WarehouseStockLine { CompanyId = 1, StockItemId = 4, Quantity = 100m } },
        });
        _db.WarehouseStockDocuments.Add(new WarehouseStockDocument
        {
            Id = 4, CompanyId = 2, WarehouseId = 3, DocumentNo = "D4", Status = WarehouseStockDocumentStatus.Approved,
            Lines = { new WarehouseStockLine { CompanyId = 2, StockItemId = 3, Quantity = 50m } },
        });
        _db.SaveChanges();

        var cards = await new GetWarehouseDocumentCardsQueryHandler(new WarehouseStockDocumentRepository(_db), _user).Handle(new GetWarehouseDocumentCardsQuery(), default);

        Assert.Equal((3, 2, 1, 10m, 2), (cards.Total, cards.Approved, cards.Draft, cards.ReceivedQuantity, cards.ReceivedProductCount));
    }
}
