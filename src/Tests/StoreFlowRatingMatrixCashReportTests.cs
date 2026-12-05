using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Access;
using Application.StoreMode.Bulk.Dtos.Request;
using Application.StoreMode.Bulk.Models;
using Application.StoreMode.Bulk.Queries.SearchStoreBulkItems;
using Application.StoreMode.Reports.Dtos.Request;
using Application.StoreMode.Reports.Queries.GetStoreCashReport;
using Application.StoreMode.Reports.Queries.GetStoreProductFlow;
using Application.StoreMode.Reports.Queries.GetStoreProductFlowLines;
using Application.StoreMode.Reports.Queries.GetStoreProductRating;
using Application.StoreMode.Reports.Queries.GetStoreSalesMatrix;
using Domain.Entities;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>The store's product flow, product rating, sales matrix and cash report, plus the bulk search guard.</summary>
public class StoreFlowRatingMatrixCashReportTests
{
    private const int Company = 1;
    private static readonly DateTime Noon = new(2026, 11, 15, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Day = new(2026, 11, 15);

    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly StoreRepository _store;
    private readonly StoreReportRepository _reports;
    private StoreAccessService Access() => new(new StoreAccessRepository(_db), _user);

    public StoreFlowRatingMatrixCashReportTests()
    {
        _user.UserId.Returns(7);
        _user.CompanyId.Returns(Company);
        _store = new StoreRepository(_db);
        _reports = new StoreReportRepository(_db);

        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = Company, Name = "Mərkəz" });
        _db.Restaurants.Add(new Restaurant { Id = 2, CompanyId = Company, Name = "Sahil" });
        _db.Warehouses.Add(new Domain.Entities.Warehouse { Id = 1, CompanyId = Company, RestaurantId = 1, Name = "A1" });
        _db.Warehouses.Add(new Domain.Entities.Warehouse { Id = 2, CompanyId = Company, RestaurantId = 2, Name = "A2" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 1, CompanyId = Company, RestaurantId = 1, WarehouseId = 1, Name = "K1" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 2, CompanyId = Company, RestaurantId = 2, WarehouseId = 2, Name = "K2" });
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 1, CompanyId = Company, StoreCashRegisterId = 1, RestaurantId = 1, CashierUserId = 7, OpenedAtUtc = Noon, CashDifference = -2m, ExpectedCash = 100m, ActualCash = 98m });
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 2, CompanyId = Company, StoreCashRegisterId = 2, RestaurantId = 2, CashierUserId = 8, OpenedAtUtc = Noon, CashDifference = 5m });
        _db.StoreCustomers.Add(new StoreCustomer { Id = 1, CompanyId = Company, Code = "C1", Name = "Əli" });
        _db.StoreProducts.Add(new StoreProduct { Id = 1, CompanyId = Company, Name = "Süd", Sku = "MILK", SalePrice = 2m, Unit = UnitOfMeasure.Piece });
        _db.StoreProducts.Add(new StoreProduct { Id = 2, CompanyId = Company, Name = "Çörək", SalePrice = 0.8m, Unit = UnitOfMeasure.Piece });
        _db.StoreProducts.Add(new StoreProduct { Id = 3, CompanyId = Company, Name = "Su", SalePrice = 0.5m, Unit = UnitOfMeasure.Piece });
        _db.StoreProductBarcodes.Add(new StoreProductBarcode { CompanyId = Company, StoreProductId = 1, Barcode = "4780001", IsPrimary = true });
        _db.SaveChanges();
    }

    private void Sale(int id, int register, int? customer, params (int Product, decimal Qty, decimal Total, decimal Cost)[] lines)
    {
        var sale = new StoreSale
        {
            Id = id, CompanyId = Company, DocumentNo = $"S-{id}", RestaurantId = register, WarehouseId = register, StoreCashRegisterId = register, StoreCashShiftId = register,
            StoreCustomerId = customer, Total = lines.Sum(l => l.Total), SubTotal = lines.Sum(l => l.Total), CreatedAtUtc = Noon,
        };
        foreach (var l in lines)
            sale.Lines.Add(new StoreSaleLine { StoreProductId = l.Product, ProductName = _db.StoreProducts.Local.FirstOrDefault(p => p.Id == l.Product)?.Name ?? $"P{l.Product}", Quantity = l.Qty, UnitPrice = l.Total / l.Qty, LineTotal = l.Total, UnitCost = l.Cost });
        _db.StoreSales.Add(sale);
        _db.SaveChanges();
    }

    // ---- product rating ----

    private GetStoreProductRatingQueryHandler Rating() => new(_reports, _user, Access());

    private void SeedRating()
    {
        Sale(1, 1, null, (1, 10m, 20m, 1m), (2, 50m, 40m, 0.4m), (3, 1m, 0.5m, 0.2m));
        Sale(2, 2, null, (1, 5m, 10m, 1m));
    }

    [Fact]
    public async Task The_rating_ranks_products_by_quantity_sold_with_their_amount_sku_and_barcode()
    {
        SeedRating();

        var r = await Rating().Handle(new GetStoreProductRatingQuery(Day, Day, false, 10), default);

        Assert.Equal(new[] { 2, 1, 3 }, r.Rows.Select(x => x.ProductId).ToArray());      // 50, 15, 1 units
        Assert.Equal(new[] { 1, 2, 3 }, r.Rows.Select(x => x.Rank).ToArray());
        var milk = r.Rows[1];
        Assert.Equal((15m, 30m, "MILK", "4780001", 2m), (milk.Quantity, milk.Amount, milk.Sku, milk.Barcode, milk.SalePrice));
        Assert.Equal((3, 66m, 70.5m), (r.ProductCount, r.TotalQuantity, r.TotalAmount));
    }

    [Fact]
    public async Task The_least_sold_view_reverses_the_order_and_take_is_kept_between_one_and_a_thousand()
    {
        SeedRating();

        var least = await Rating().Handle(new GetStoreProductRatingQuery(Day, Day, true, 2), default);
        var clamped = await Rating().Handle(new GetStoreProductRatingQuery(Day, Day, false, 0), default);

        Assert.Equal(new[] { 3, 1 }, least.Rows.Select(x => x.ProductId).ToArray());
        Assert.True(least.Least);
        Assert.Equal(3, least.ProductCount);                       // the count is of all, not of the rows shown
        Assert.Single(clamped.Rows);
    }

    [Fact]
    public async Task The_rating_of_a_period_with_no_sales_is_empty()
    {
        var r = await Rating().Handle(new GetStoreProductRatingQuery(Day, Day, false, 10), default);

        Assert.Empty(r.Rows);
        Assert.Equal((0, 0m, 0m), (r.ProductCount, r.TotalQuantity, r.TotalAmount));
    }

    // ---- sales matrix ----

    private GetStoreSalesMatrixQueryHandler Matrix() => new(_reports, _user, Access());

    private static GetStoreSalesMatrixQuery MQ(string? sortBy = null, bool desc = true, params string[] groups)
        => new(new StoreSalesMatrixRequest { From = Day, To = Day, GroupBy = groups.ToList(), SortBy = sortBy, SortDesc = desc });

    [Fact]
    public async Task The_matrix_totals_everything_and_nests_the_groups_in_the_order_asked()
    {
        Sale(1, 1, 1, (1, 10m, 20m, 1m));
        Sale(2, 2, null, (1, 5m, 10m, 1m), (2, 10m, 8m, 0.4m));

        var m = await Matrix().Handle(MQ(null, true, "register", "product"), default);

        Assert.Equal((25m, 38m, 19m), (m.Total.Quantity, m.Total.Turnover, m.Total.Profit));
        Assert.Equal(new[] { "K1", "K2" }, m.Total.Children.Select(c => c.Name).ToArray());     // by name when no sort is given
        var k2 = m.Total.Children[1];
        Assert.Equal("register", k2.Group);
        Assert.Equal(new[] { "Süd", "Çörək" }.OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase), k2.Children.Select(c => c.Name));
        Assert.Equal(18m, k2.Turnover);
        Assert.Equal(new[] { "register", "product" }, m.GroupBy.ToArray());
    }

    [Fact]
    public async Task The_matrix_figures_profit_and_profit_percent_and_names_customerless_sales()
    {
        Sale(1, 1, 1, (1, 10m, 20m, 1m));
        Sale(2, 1, null, (1, 10m, 20m, 1.5m));

        var m = await Matrix().Handle(MQ(null, true, "customer"), default);

        var named = m.Total.Children.Single(c => c.Name == "Əli");
        Assert.Equal((10m, 50m), (named.Profit, named.ProfitPercent));
        Assert.Contains(m.Total.Children, c => c.Name == "Müştərisiz");
        Assert.Equal(15m, m.Total.Profit);
    }

    [Fact]
    public async Task The_matrix_sorts_by_the_chosen_figure_in_either_direction()
    {
        Sale(1, 1, null, (1, 1m, 5m, 1m));
        Sale(2, 2, null, (2, 1m, 9m, 1m));

        Assert.Equal(new[] { "K2", "K1" }, (await Matrix().Handle(MQ("turnover", true, "register"), default)).Total.Children.Select(c => c.Name).ToArray());
        Assert.Equal(new[] { "K1", "K2" }, (await Matrix().Handle(MQ("turnover", false, "register"), default)).Total.Children.Select(c => c.Name).ToArray());
    }

    [Fact]
    public async Task The_matrix_refuses_an_unknown_grouping_or_sort_and_filters_by_register_and_product()
    {
        Sale(1, 1, null, (1, 1m, 5m, 1m), (2, 1m, 2m, 1m));
        Sale(2, 2, null, (1, 1m, 9m, 1m));

        await Assert.ThrowsAsync<BadRequestException>(() => Matrix().Handle(MQ(null, true, "planet"), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Matrix().Handle(MQ("karma", true, "day"), default));

        var filtered = await Matrix().Handle(new GetStoreSalesMatrixQuery(new StoreSalesMatrixRequest
        {
            From = Day, To = Day, GroupBy = new() { "day" }, RegisterIds = new() { 1 }, ProductIds = new() { 1 },
        }), default);
        Assert.Equal(5m, filtered.Total.Turnover);
    }

    // ---- product flow ----

    private GetStoreProductFlowQueryHandler Flow() => new(_reports, _user, Access());

    private void Move(int id, int wh, int product, decimal qty, decimal cost, DateTime at, StoreStockMovementType type, decimal after = 0m)
    {
        _db.StoreStockMovements.Add(new StoreStockMovement { Id = id, CompanyId = Company, WarehouseId = wh, StoreProductId = product, Type = type, Quantity = qty, UnitCost = cost, CreatedAtUtc = at, BalanceAfter = after, DocumentNo = $"D-{id}" });
        _db.SaveChanges();
    }

    [Fact]
    public async Task The_flow_puts_each_kind_of_movement_in_its_column_and_closes_opening_plus_movements()
    {
        Move(1, 1, 1, 10, 1m, Noon.AddDays(-9), StoreStockMovementType.Purchase);        // opening
        Move(2, 1, 1, 5, 1m, Noon, StoreStockMovementType.Purchase);
        Move(3, 1, 1, -4, 1m, Noon, StoreStockMovementType.Sale);
        Move(4, 1, 1, 1, 1m, Noon, StoreStockMovementType.SaleCancel);                   // counts as a sale return
        Move(5, 1, 1, -2, 1m, Noon, StoreStockMovementType.Waste);

        var flow = await Flow().Handle(new GetStoreProductFlowQuery(Day, Day, null, null, null), default);

        var row = Assert.Single(flow.Rows);
        Assert.Equal((10m, 5m, -4m, 1m, -2m), (row.Opening.Qty, row.Moves["purchase"].Qty, row.Moves["sale"].Qty, row.Moves["saleReturn"].Qty, row.Moves["waste"].Qty));
        Assert.Equal(10m, row.Closing.Qty);                                               // 10 + 5 − 4 + 1 − 2
        Assert.Equal(row.Closing.Qty, flow.Total.Closing.Qty);
    }

    [Fact]
    public async Task The_flow_has_a_row_per_warehouse_and_product_filters_work_and_a_limited_user_is_kept_in_their_branch()
    {
        Move(1, 1, 1, 5, 1m, Noon, StoreStockMovementType.Purchase);
        Move(2, 2, 1, 7, 1m, Noon, StoreStockMovementType.Purchase);
        Move(3, 1, 2, 3, 1m, Noon, StoreStockMovementType.Purchase);

        Assert.Equal(3, (await Flow().Handle(new GetStoreProductFlowQuery(Day, Day, null, null, null), default)).Rows.Count);
        Assert.Equal(2, (await Flow().Handle(new GetStoreProductFlowQuery(Day, Day, null, null, 1), default)).Rows.Count);
        Assert.Equal(2, (await Flow().Handle(new GetStoreProductFlowQuery(Day, Day, 1, null, null), default)).Rows.Count);

        _db.StoreUserBranches.Add(new StoreUserBranch { CompanyId = Company, UserId = 7, RestaurantId = 2 });
        _db.SaveChanges();
        var limited = new GetStoreProductFlowQueryHandler(_reports, _user, Access());
        Assert.All((await limited.Handle(new GetStoreProductFlowQuery(Day, Day, null, null, null), default)).Rows, r => Assert.Equal(2, r.WarehouseId));
        await Assert.ThrowsAsync<BadRequestException>(() => limited.Handle(new GetStoreProductFlowQuery(Day, Day, 1, null, null), default));
    }

    [Fact]
    public async Task The_flow_lines_of_a_product_are_its_movements_of_the_period_oldest_first_with_value_and_balance()
    {
        Move(1, 1, 1, 10, 2m, Noon.AddDays(-3), StoreStockMovementType.Purchase, after: 10m);     // before the period
        Move(2, 1, 1, 5, 2m, Noon, StoreStockMovementType.Purchase, after: 15m);
        Move(3, 1, 1, -3, 2m, Noon.AddHours(1), StoreStockMovementType.Sale, after: 12m);
        Move(4, 1, 2, 9, 1m, Noon, StoreStockMovementType.Purchase);

        var lines = await new GetStoreProductFlowLinesQueryHandler(_reports, _user, Access()).Handle(new GetStoreProductFlowLinesQuery(1, Day, Day, null), default);

        Assert.Equal(new[] { "purchase", "sale" }, lines.Select(l => l.Bucket).ToArray());
        Assert.Equal((10m, 15m, "D-2", "A1"), (lines[0].Value, lines[0].BalanceAfter, lines[0].DocumentNo, lines[0].WarehouseName));
        Assert.Equal(-6m, lines[1].Value);
    }

    // ---- cash report ----

    private GetStoreCashReportQueryHandler CashReport() => new(_reports, _store, _user, Access());

    [Fact]
    public async Task The_cash_report_totals_money_put_in_and_taken_out_and_the_difference_of_the_closed_shifts()
    {
        _db.StoreCashMovements.Add(new StoreCashMovement { CompanyId = Company, StoreCashShiftId = 1, Type = StoreCashMovementType.In, Amount = 40m, Reason = "qoyuldu", CreatedAtUtc = Noon, CreatedByUserId = 7 });
        _db.StoreCashMovements.Add(new StoreCashMovement { CompanyId = Company, StoreCashShiftId = 1, Type = StoreCashMovementType.Out, Amount = 15m, Reason = "çıxarıldı", CreatedAtUtc = Noon.AddHours(1) });
        _db.StoreCashMovements.Add(new StoreCashMovement { CompanyId = Company, StoreCashShiftId = 2, Type = StoreCashMovementType.Out, Amount = 5m, Reason = "x", CreatedAtUtc = Noon });
        _db.StoreCashMovements.Add(new StoreCashMovement { CompanyId = Company, StoreCashShiftId = 1, Type = StoreCashMovementType.In, Amount = 999m, Reason = "köhnə", CreatedAtUtc = Noon.AddDays(-9) });
        _db.SaveChanges();

        var r = await CashReport().Handle(new GetStoreCashReportQuery(Day, Day, null), default);

        Assert.Equal((40m, 20m, 3m), (r.TotalIn, r.TotalOut, r.TotalDifference));        // −2 + 5
        Assert.Equal(3, r.Movements.Count);
        Assert.Equal(2, r.Shifts.Count);
        var mine = r.Shifts.Single(s => s.ShiftId == 1);
        Assert.Equal(("K1", 100m, 98m, -2m), (mine.RegisterName, mine.ExpectedCash, mine.ActualCash, mine.CashDifference));
        Assert.Contains(r.Movements, x => x.Reason == "qoyuldu");
    }

    [Fact]
    public async Task The_cash_report_can_be_limited_to_a_branch_and_a_limited_user_sees_only_their_branch()
    {
        _db.StoreCashMovements.Add(new StoreCashMovement { CompanyId = Company, StoreCashShiftId = 1, Type = StoreCashMovementType.In, Amount = 40m, Reason = "a", CreatedAtUtc = Noon });
        _db.StoreCashMovements.Add(new StoreCashMovement { CompanyId = Company, StoreCashShiftId = 2, Type = StoreCashMovementType.In, Amount = 7m, Reason = "b", CreatedAtUtc = Noon });
        _db.SaveChanges();

        var oneBranch = await CashReport().Handle(new GetStoreCashReportQuery(Day, Day, 2), default);
        Assert.Equal((7m, 1), (oneBranch.TotalIn, oneBranch.Shifts.Count));

        _db.StoreUserBranches.Add(new StoreUserBranch { CompanyId = Company, UserId = 7, RestaurantId = 1 });
        _db.SaveChanges();
        var limited = await new GetStoreCashReportQueryHandler(_reports, _store, _user, Access()).Handle(new GetStoreCashReportQuery(Day, Day, null), default);
        Assert.Equal((40m, 1), (limited.TotalIn, limited.Shifts.Count));
    }

    // ---- bulk search ----

    [Fact]
    public async Task The_bulk_search_needs_at_least_one_type_and_asks_the_repository_once_per_known_type()
    {
        var repo = Substitute.For<IStoreBulkRepository>();
        repo.SearchAsync(Company, Arg.Any<StoreBulkObjectType>(), Arg.Any<DateTime?>(), Arg.Any<DateTime?>(), Arg.Any<string?>(), 7, Arg.Any<CancellationToken>())
            .Returns(ci => new List<StoreBulkRecord> { new() { Type = ci.Arg<StoreBulkObjectType>(), Id = 1, IsMarked = ci.Arg<StoreBulkObjectType>() == StoreBulkObjectType.Sales } });
        var handler = new SearchStoreBulkItemsQueryHandler(repo, _user);

        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(new SearchStoreBulkItemsQuery(new StoreBulkSearchRequest()), default));

        var found = await handler.Handle(new SearchStoreBulkItemsQuery(new StoreBulkSearchRequest
        {
            Types = { StoreBulkObjectType.Customers, StoreBulkObjectType.Customers, StoreBulkObjectType.Sales, (StoreBulkObjectType)9999 }, Search = "  ",
        }), default);

        Assert.Equal(2, found.Count);
        await repo.Received(1).SearchAsync(Company, StoreBulkObjectType.Customers, null, null, null, 7, Arg.Any<CancellationToken>());
        await repo.DidNotReceive().SearchAsync(Company, (StoreBulkObjectType)9999, Arg.Any<DateTime?>(), Arg.Any<DateTime?>(), Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<CancellationToken>());

        var marked = await handler.Handle(new SearchStoreBulkItemsQuery(new StoreBulkSearchRequest
        {
            Types = { StoreBulkObjectType.Customers, StoreBulkObjectType.Sales }, MarkedOnly = true,
        }), default);
        Assert.Equal(StoreBulkObjectType.Sales, marked.Single().Type);
    }

    [Fact]
    public async Task The_bulk_search_turns_the_days_into_the_business_range_and_passes_a_trimmed_search_text()
    {
        var repo = Substitute.For<IStoreBulkRepository>();
        repo.SearchAsync(default, default, default, default, default, default, default).ReturnsForAnyArgs(new List<StoreBulkRecord>());
        DateTime? from = null, to = null; string? text = null;
        repo.SearchAsync(Arg.Any<int>(), Arg.Any<StoreBulkObjectType>(), Arg.Do<DateTime?>(f => from = f), Arg.Do<DateTime?>(t => to = t), Arg.Do<string?>(s => text = s), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new List<StoreBulkRecord>());

        await new SearchStoreBulkItemsQueryHandler(repo, _user).Handle(new SearchStoreBulkItemsQuery(new StoreBulkSearchRequest
        {
            Types = { StoreBulkObjectType.Sales }, From = new DateTime(2026, 11, 1, 15, 0, 0), To = new DateTime(2026, 11, 3, 8, 0, 0), Search = "S-1",
        }), default);

        Assert.Equal(TimeSpan.FromDays(3), to - from);        // the first day through the end of the last, whole days
        Assert.Equal("S-1", text);
    }
}
