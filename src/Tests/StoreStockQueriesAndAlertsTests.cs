using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.StoreMode.Access;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Reports.Dtos.Response;
using Application.StoreMode.Reports.Queries.GetStoreAlerts;
using Application.StoreMode.Reports.Queries.GetStoreCustomerDebtReport;
using Application.StoreMode.Stock.Queries.GetStoreMovements;
using Application.StoreMode.Stock.Queries.GetStoreStock;
using Application.StoreMode.Trade.Queries.GetStorePriceHistory;
using Application.StoreMode.Trade.Queries.GetStoreSupplierDebtReport;
using Application.StoreMode.WarehouseOps.Queries.GetStoreInventories;
using Application.StoreMode.WarehouseOps.Queries.GetStoreInventory;
using Domain.Constants;
using Domain.Entities;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using MediatR;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>The store stock views (balances, movements, price history, inventories) and the alerts the dashboard shows each user.</summary>
public class StoreStockQueriesAndAlertsTests
{
    private const int Company = 1;

    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly StoreRepository _store;
    private readonly StoreTradeRepository _trade;
    private readonly StoreWarehouseOpsRepository _ops;
    private readonly StoreAccessService _access;

    public StoreStockQueriesAndAlertsTests()
    {
        _user.UserId.Returns(7);
        _user.CompanyId.Returns(Company);
        _store = new StoreRepository(_db);
        _trade = new StoreTradeRepository(_db);
        _ops = new StoreWarehouseOpsRepository(_db);
        _access = new StoreAccessService(new StoreAccessRepository(_db), _user);

        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = Company, Name = "Mərkəz" });
        _db.Restaurants.Add(new Restaurant { Id = 2, CompanyId = Company, Name = "Sahil" });
        _db.Warehouses.Add(new Domain.Entities.Warehouse { Id = 1, CompanyId = Company, RestaurantId = 1, Name = "A1" });
        _db.Warehouses.Add(new Domain.Entities.Warehouse { Id = 2, CompanyId = Company, RestaurantId = 2, Name = "A2" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 1, CompanyId = Company, RestaurantId = 1, WarehouseId = 1, Name = "K1" });
        _db.StoreProducts.Add(new StoreProduct { Id = 1, CompanyId = Company, Name = "Süd", Sku = "MILK", AverageCost = 1.5m, MinimumStock = 5, Unit = UnitOfMeasure.Piece });
        _db.StoreProducts.Add(new StoreProduct { Id = 2, CompanyId = Company, Name = "Çörək", AverageCost = 0.4m, MinimumStock = 0, Unit = UnitOfMeasure.Piece });
        _db.StoreProductBarcodes.Add(new StoreProductBarcode { CompanyId = Company, StoreProductId = 1, Barcode = "4780001", IsPrimary = true });
        _db.StoreStockBalances.Add(new StoreStockBalance { CompanyId = Company, WarehouseId = 1, StoreProductId = 1, Quantity = 4 });
        _db.StoreStockBalances.Add(new StoreStockBalance { CompanyId = Company, WarehouseId = 1, StoreProductId = 2, Quantity = 30 });
        _db.StoreStockBalances.Add(new StoreStockBalance { CompanyId = Company, WarehouseId = 2, StoreProductId = 1, Quantity = 20 });
        _db.StoreStockBalances.Add(new StoreStockBalance { CompanyId = 2, WarehouseId = 1, StoreProductId = 1, Quantity = 999 });
        _db.SaveChanges();
    }

    // ---- stock ----

    private GetStoreStockQueryHandler Stock() => new(_store, _user, _access);

    [Fact]
    public async Task The_stock_list_shows_quantity_low_flag_value_and_primary_barcode_ordered_by_product()
    {
        var list = await Stock().Handle(new GetStoreStockQuery(1, null, false), default);

        Assert.Equal(new[] { "Çörək", "Süd" }, list.Select(r => r.ProductName).ToArray());
        var milk = list.Single(r => r.ProductId == 1);
        Assert.Equal((4m, true, 6m, "4780001", "A1"), (milk.Quantity, milk.IsLow, milk.Value, milk.PrimaryBarcode, milk.WarehouseName));
        Assert.False(list.Single(r => r.ProductId == 2).IsLow);
    }

    [Fact]
    public async Task The_stock_list_filters_by_warehouse_text_and_low_stock_and_never_shows_another_company()
    {
        Assert.Equal(3, (await Stock().Handle(new GetStoreStockQuery(null, null, false), default)).Count);
        Assert.Equal(new[] { 1, 2 }, (await Stock().Handle(new GetStoreStockQuery(null, "SÜD", false), default)).Select(r => r.WarehouseId).OrderBy(x => x).ToArray());
        Assert.Equal(new[] { 1 }, (await Stock().Handle(new GetStoreStockQuery(null, "milk", true), default)).Select(r => r.WarehouseId).ToArray());
        Assert.Equal(new[] { 1 }, (await Stock().Handle(new GetStoreStockQuery(null, "4780001", true), default)).Select(r => r.WarehouseId).ToArray());
        Assert.Empty(await Stock().Handle(new GetStoreStockQuery(null, "yoxdur", false), default));
    }

    [Fact]
    public async Task A_user_limited_to_a_branch_sees_only_that_branchs_warehouses_and_cannot_ask_for_another()
    {
        _db.StoreUserBranches.Add(new StoreUserBranch { CompanyId = Company, UserId = 7, RestaurantId = 2 });
        _db.SaveChanges();

        Assert.Equal(new[] { 2 }, (await Stock().Handle(new GetStoreStockQuery(null, null, false), default)).Select(r => r.WarehouseId).ToArray());
        await Assert.ThrowsAsync<BadRequestException>(() => Stock().Handle(new GetStoreStockQuery(1, null, false), default));
    }

    // ---- movements ----

    private GetStoreMovementsQueryHandler Movements() => new(_store, _user, _access);

    private void Move(int id, int warehouse, int product, decimal qty, DateTime at, StoreStockMovementType type = StoreStockMovementType.Purchase, int company = Company)
    {
        _db.StoreStockMovements.Add(new StoreStockMovement { Id = id, CompanyId = company, WarehouseId = warehouse, StoreProductId = product, Type = type, Quantity = qty, BalanceBefore = 0, BalanceAfter = qty, UnitCost = 1m, CreatedAtUtc = at, DocumentNo = $"D-{id}", CreatedByUserId = 7 });
        _db.SaveChanges();
    }

    [Fact]
    public async Task Movements_come_newest_first_with_names_and_balances_and_filter_by_warehouse_and_product()
    {
        var t = new DateTime(2026, 11, 15, 12, 0, 0, DateTimeKind.Utc);
        Move(1, 1, 1, 10, t); Move(2, 1, 2, 5, t.AddHours(1)); Move(3, 2, 1, 7, t.AddHours(2)); Move(4, 1, 1, 1, t, company: 2);

        var all = await Movements().Handle(new GetStoreMovementsQuery(null, null, null, null, 100), default);

        Assert.Equal(new[] { 3, 2, 1 }, all.Select(m => m.Id).ToArray());
        Assert.Equal(("A2", "Süd", "Purchase", "D-3", 7m), (all[0].WarehouseName, all[0].ProductName, all[0].TypeName, all[0].DocumentNo, all[0].BalanceAfter));
        Assert.Equal(new[] { 2, 1 }, (await Movements().Handle(new GetStoreMovementsQuery(1, null, null, null, 100), default)).Select(m => m.Id).ToArray());
        Assert.Equal(new[] { 3, 1 }, (await Movements().Handle(new GetStoreMovementsQuery(null, 1, null, null, 100), default)).Select(m => m.Id).ToArray());
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 2)]
    [InlineData(100000, 3)]
    public async Task The_number_of_movements_asked_for_is_kept_between_one_and_the_limit(int take, int expected)
    {
        var t = new DateTime(2026, 11, 15, 12, 0, 0, DateTimeKind.Utc);
        Move(1, 1, 1, 1, t); Move(2, 1, 1, 1, t.AddHours(1)); Move(3, 1, 1, 1, t.AddHours(2));

        Assert.Equal(expected, (await Movements().Handle(new GetStoreMovementsQuery(null, null, null, null, take), default)).Count);
    }

    [Fact]
    public async Task Movements_of_a_day_are_cut_by_the_business_day_range()
    {
        var t = new DateTime(2026, 11, 15, 12, 0, 0, DateTimeKind.Utc);
        Move(1, 1, 1, 1, t.AddDays(-5)); Move(2, 1, 1, 1, t); Move(3, 1, 1, 1, t.AddDays(5));

        var result = await Movements().Handle(new GetStoreMovementsQuery(null, null, new DateTime(2026, 11, 15), new DateTime(2026, 11, 15), 100), default);

        Assert.Equal(new[] { 2 }, result.Select(m => m.Id).ToArray());
    }

    // ---- price history ----

    [Fact]
    public async Task The_price_history_of_a_product_is_newest_first_with_who_changed_it_and_only_this_products()
    {
        var t = new DateTime(2026, 11, 15, 12, 0, 0, DateTimeKind.Utc);
        _db.StorePriceHistories.Add(new StorePriceHistory { CompanyId = Company, StoreProductId = 1, PriceType = StorePriceType.Sale, OldPrice = null, NewPrice = 2m, EffectiveFromUtc = t });
        _db.StorePriceHistories.Add(new StorePriceHistory { CompanyId = Company, StoreProductId = 1, PriceType = StorePriceType.Sale, OldPrice = 2m, NewPrice = 2.5m, EffectiveFromUtc = t.AddDays(1), Reason = "bahalaşma" });
        _db.StorePriceHistories.Add(new StorePriceHistory { CompanyId = Company, StoreProductId = 2, PriceType = StorePriceType.Sale, NewPrice = 1m, EffectiveFromUtc = t });
        _db.StorePriceHistories.Add(new StorePriceHistory { CompanyId = 2, StoreProductId = 1, PriceType = StorePriceType.Sale, NewPrice = 9m, EffectiveFromUtc = t });
        _db.SaveChanges();

        var list = await new GetStorePriceHistoryQueryHandler(_trade, _store, _user).Handle(new GetStorePriceHistoryQuery(1), default);

        Assert.Equal(new[] { 2.5m, 2m }, list.Select(h => h.NewPrice).ToArray());
        Assert.Equal((2m, "Sale", "bahalaşma"), (list[0].OldPrice, list[0].PriceTypeName, list[0].Reason));
    }

    // ---- inventories ----

    private void SeedInventories()
    {
        _db.StoreInventories.Add(new StoreInventory { Id = 1, CompanyId = Company, DocumentNo = "INV-1", WarehouseId = 1, Status = StoreInventoryStatus.Draft, CreatedAtUtc = new DateTime(2026, 11, 1) });
        _db.StoreInventories.Add(new StoreInventory { Id = 2, CompanyId = Company, DocumentNo = "INV-2", WarehouseId = 2, Status = StoreInventoryStatus.Confirmed, CreatedAtUtc = new DateTime(2026, 11, 2) });
        _db.StoreInventories.Add(new StoreInventory { Id = 3, CompanyId = 2, DocumentNo = "INV-3", WarehouseId = 1 });
        _db.StoreInventoryLines.Add(new StoreInventoryLine { StoreInventoryId = 1, StoreProductId = 1, ExpectedQuantity = 10, CountedQuantity = 8, UnitCost = 1.5m });
        _db.StoreInventoryLines.Add(new StoreInventoryLine { StoreInventoryId = 1, StoreProductId = 2, ExpectedQuantity = 10, CountedQuantity = 12, UnitCost = 0.4m });
        _db.StoreInventoryLines.Add(new StoreInventoryLine { StoreInventoryId = 1, StoreProductId = 2, ExpectedQuantity = 5, CountedQuantity = null, UnitCost = 0.4m });
        _db.SaveChanges();
    }

    private GetStoreInventoriesQueryHandler Inventories() => new(_ops, _store, _user, _access);
    private GetStoreInventoryQueryHandler Inventory() => new(_ops, _store, _user, _access);

    [Fact]
    public async Task The_inventory_list_filters_by_warehouse_and_status_without_lines_and_never_shows_another_company()
    {
        SeedInventories();

        var all = await Inventories().Handle(new GetStoreInventoriesQuery(null, null), default);

        Assert.Equal(new[] { "INV-2", "INV-1" }, all.Select(i => i.DocumentNo).ToArray());
        Assert.All(all, i => Assert.Empty(i.Lines));
        Assert.Equal(new[] { "INV-2" }, (await Inventories().Handle(new GetStoreInventoriesQuery(null, StoreInventoryStatus.Confirmed), default)).Select(i => i.DocumentNo).ToArray());
        Assert.Equal(new[] { "INV-1" }, (await Inventories().Handle(new GetStoreInventoriesQuery(1, null), default)).Select(i => i.DocumentNo).ToArray());
    }

    [Fact]
    public async Task While_counting_the_difference_is_live_and_uncounted_lines_count_as_no_difference()
    {
        SeedInventories();

        var inv = await Inventory().Handle(new GetStoreInventoryQuery(1), default);

        Assert.Equal((3, 2, 2), (inv.LineCount, inv.CountedCount, inv.DifferenceCount));
        Assert.Equal(0.8m, inv.SurplusValue);              // +2 × 0.4
        Assert.Equal(-3m, inv.ShortageValue);              // −2 × 1.5
        Assert.Equal(3, inv.Lines.Count);
        Assert.Equal(new[] { -2m, 0m, 2m }, inv.Lines.Select(l => l.Difference).OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task A_foreign_or_missing_inventory_is_not_found_and_a_limited_user_cannot_open_another_branchs()
    {
        SeedInventories();

        await Assert.ThrowsAsync<NotFoundException>(() => Inventory().Handle(new GetStoreInventoryQuery(3), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Inventory().Handle(new GetStoreInventoryQuery(99), default));

        _db.StoreUserBranches.Add(new StoreUserBranch { CompanyId = Company, UserId = 7, RestaurantId = 2 });
        _db.SaveChanges();
        await Assert.ThrowsAsync<BadRequestException>(() => Inventory().Handle(new GetStoreInventoryQuery(1), default));
        Assert.Equal(new[] { "INV-2" }, (await Inventories().Handle(new GetStoreInventoriesQuery(null, null), default)).Select(i => i.DocumentNo).ToArray());
    }

    // ---- alerts ----

    private readonly IMediator _mediator = Substitute.For<IMediator>();

    private GetStoreAlertsQueryHandler Alerts() => new(_store, _ops, _mediator, _user);

    private void Grant(params string[] permissions)
        => _user.HasPermission(Arg.Any<string>()).Returns(ci => permissions.Contains(ci.Arg<string>()));

    [Fact]
    public async Task A_user_with_no_store_permissions_gets_no_alerts()
    {
        Grant();

        Assert.Empty(await Alerts().Handle(new GetStoreAlertsQuery(), default));
        await _mediator.DidNotReceiveWithAnyArgs().Send<StoreSupplierDebtReportResponse>(default!, default);
    }

    [Fact]
    public async Task Low_stock_is_announced_with_the_first_names_only_to_those_who_may_see_stock()
    {
        Grant(AppPermissions.StoreStockView);

        var alerts = await Alerts().Handle(new GetStoreAlertsQuery(), default);

        var low = Assert.Single(alerts);
        Assert.Equal(("LowStock", "warning"), (low.Kind, low.Severity));
        Assert.Contains("1 məhsul", low.Message);
        Assert.Contains("Süd", low.Message);

        Grant();
        Assert.Empty(await Alerts().Handle(new GetStoreAlertsQuery(), default));
    }

    [Fact]
    public async Task A_shift_open_for_more_than_twelve_hours_is_announced_and_a_fresh_one_is_not()
    {
        Grant(AppPermissions.StoreReportView);
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 1, CompanyId = Company, StoreCashRegisterId = 1, RestaurantId = 1, CashierUserId = 7, OpenedAtUtc = DateTime.UtcNow.AddHours(-2) });
        _db.SaveChanges();
        Assert.Empty(await Alerts().Handle(new GetStoreAlertsQuery(), default));

        _db.StoreCashShifts.Add(new StoreCashShift { Id = 2, CompanyId = Company, StoreCashRegisterId = 1, RestaurantId = 1, CashierUserId = 8, OpenedAtUtc = DateTime.UtcNow.AddHours(-20) });
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 3, CompanyId = Company, StoreCashRegisterId = 1, RestaurantId = 1, CashierUserId = 9, OpenedAtUtc = DateTime.UtcNow.AddHours(-30), Status = StoreShiftStatus.Closed });
        _db.SaveChanges();

        var alert = Assert.Single(await Alerts().Handle(new GetStoreAlertsQuery(), default));
        Assert.Equal("ShiftOpenTooLong", alert.Kind);
        Assert.Contains("1 növbə", alert.Message);
        Assert.Contains("K1", alert.Message);
    }

    [Fact]
    public async Task Overdue_supplier_debt_is_a_danger_and_old_customer_debt_a_warning_each_only_for_its_permission()
    {
        _mediator.Send(Arg.Any<GetStoreSupplierDebtReportQuery>(), Arg.Any<CancellationToken>()).Returns(new StoreSupplierDebtReportResponse
        {
            TotalOverdue = 80m,
            Suppliers = new() { new StoreSupplierDebtResponse { SupplierName = "A", Overdue1To30 = 80m } },
        });
        _mediator.Send(Arg.Any<GetStoreCustomerDebtReportQuery>(), Arg.Any<CancellationToken>()).Returns(new StoreCustomerDebtReportResponse { TotalOver30 = 55m });

        Grant(AppPermissions.StoreSupplierView);
        var supplier = Assert.Single(await Alerts().Handle(new GetStoreAlertsQuery(), default));
        Assert.Equal(("SupplierOverdue", "danger"), (supplier.Kind, supplier.Severity));
        Assert.Contains("80.00", supplier.Message);

        Grant(AppPermissions.StoreReportFinance);
        var customer = Assert.Single(await Alerts().Handle(new GetStoreAlertsQuery(), default));
        Assert.Equal(("CustomerOverdue", "warning"), (customer.Kind, customer.Severity));
        Assert.Contains("55.00", customer.Message);
    }

    [Fact]
    public async Task No_overdue_debt_means_no_debt_alert()
    {
        _mediator.Send(Arg.Any<GetStoreSupplierDebtReportQuery>(), Arg.Any<CancellationToken>()).Returns(new StoreSupplierDebtReportResponse());
        _mediator.Send(Arg.Any<GetStoreCustomerDebtReportQuery>(), Arg.Any<CancellationToken>()).Returns(new StoreCustomerDebtReportResponse());
        Grant(AppPermissions.StoreSupplierView, AppPermissions.StoreReportFinance);

        Assert.Empty(await Alerts().Handle(new GetStoreAlertsQuery(), default));
    }

    [Fact]
    public async Task A_transfer_on_the_road_for_more_than_three_days_is_announced_with_its_numbers()
    {
        Grant(AppPermissions.StoreTransferView);
        _db.StoreTransfers.Add(new StoreTransfer { Id = 1, CompanyId = Company, DocumentNo = "TR-1", FromWarehouseId = 1, ToWarehouseId = 2, Status = StoreTransferStatus.Shipped, ShippedAtUtc = DateTime.UtcNow.AddDays(-5) });
        _db.StoreTransfers.Add(new StoreTransfer { Id = 2, CompanyId = Company, DocumentNo = "TR-2", FromWarehouseId = 1, ToWarehouseId = 2, Status = StoreTransferStatus.Shipped, ShippedAtUtc = DateTime.UtcNow.AddDays(-1) });
        _db.StoreTransfers.Add(new StoreTransfer { Id = 3, CompanyId = Company, DocumentNo = "TR-3", FromWarehouseId = 1, ToWarehouseId = 2, Status = StoreTransferStatus.Received, ShippedAtUtc = DateTime.UtcNow.AddDays(-9) });
        _db.StoreTransfers.Add(new StoreTransfer { Id = 4, CompanyId = Company, DocumentNo = "TR-4", FromWarehouseId = 1, ToWarehouseId = 2, Status = StoreTransferStatus.PartiallyReceived, ShippedAtUtc = DateTime.UtcNow.AddDays(-4) });
        _db.SaveChanges();

        var alert = Assert.Single(await Alerts().Handle(new GetStoreAlertsQuery(), default));

        Assert.Equal("TransferStuck", alert.Kind);
        Assert.Contains("2 transfer", alert.Message);
        Assert.Contains("TR-1", alert.Message);
        Assert.DoesNotContain("TR-2", alert.Message);
    }
}
