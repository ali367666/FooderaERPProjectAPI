using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.StoreMode.Access;
using Application.StoreMode.Reports.Queries.GetStoreSalesReport;
using Application.StoreMode.Reports.Queries.GetStoreStockReport;
using Application.StoreMode.Reports.Queries.GetStoreStockSummary;
using Domain.Entities;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>The sales report (by day, product, category, cashier, till, payment), the stock report and the stock summary of the store.</summary>
public class StoreSalesAndStockReportsTests
{
    private const int Company = 1;
    private static readonly DateTime Noon = new(2026, 11, 15, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Day = new(2026, 11, 15);

    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly StoreRepository _store;
    private readonly StoreReportRepository _reports;
    private readonly StoreAccessService _access;

    public StoreSalesAndStockReportsTests()
    {
        _user.UserId.Returns(7);
        _user.CompanyId.Returns(Company);
        _store = new StoreRepository(_db);
        _reports = new StoreReportRepository(_db);
        _access = new StoreAccessService(new StoreAccessRepository(_db), _user);

        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = Company, Name = "Mərkəz" });
        _db.Restaurants.Add(new Restaurant { Id = 2, CompanyId = Company, Name = "Sahil" });
        _db.Warehouses.Add(new Domain.Entities.Warehouse { Id = 1, CompanyId = Company, RestaurantId = 1, Name = "A1" });
        _db.Warehouses.Add(new Domain.Entities.Warehouse { Id = 2, CompanyId = Company, RestaurantId = 2, Name = "A2" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 1, CompanyId = Company, RestaurantId = 1, WarehouseId = 1, Name = "K1" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 2, CompanyId = Company, RestaurantId = 2, WarehouseId = 2, Name = "K2" });
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 1, CompanyId = Company, StoreCashRegisterId = 1, RestaurantId = 1, CashierUserId = 7 });
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 2, CompanyId = Company, StoreCashRegisterId = 2, RestaurantId = 2, CashierUserId = 8 });
        _db.StoreCategories.Add(new StoreCategory { Id = 1, CompanyId = Company, Name = "Süd" });
        _db.StoreProducts.Add(new StoreProduct { Id = 1, CompanyId = Company, Name = "Süd 1L", CategoryId = 1, AverageCost = 1m, MinimumStock = 5, PurchasePrice = 1m, SalePrice = 2m, Unit = UnitOfMeasure.Piece });
        _db.StoreProducts.Add(new StoreProduct { Id = 2, CompanyId = Company, Name = "Çörək", AverageCost = 0.4m, PurchasePrice = 0.4m, SalePrice = 0.8m, Unit = UnitOfMeasure.Piece });
        _db.StoreProducts.Add(new StoreProduct { Id = 3, CompanyId = Company, Name = "Satılmayan", AverageCost = 5m, Unit = UnitOfMeasure.Piece });
        _db.SaveChanges();
    }

    private void Sale(int id, int register, int cashier, decimal total, decimal cash, decimal card, (int Product, decimal Qty, decimal Total, decimal Cost)[] lines,
        decimal change = 0m, StoreSaleStatus status = StoreSaleStatus.Completed, DateTime? at = null)
    {
        var sale = new StoreSale
        {
            Id = id, CompanyId = Company, DocumentNo = $"S-{id}", RestaurantId = register, WarehouseId = register, StoreCashRegisterId = register, StoreCashShiftId = register,
            Status = status, Total = total, SubTotal = total, ChangeAmount = change, CreatedAtUtc = at ?? Noon, CreatedByUserId = cashier,
        };
        if (cash > 0) sale.Payments.Add(new StoreSalePayment { Method = StorePaymentMethod.Cash, Amount = cash });
        if (card > 0) sale.Payments.Add(new StoreSalePayment { Method = StorePaymentMethod.Card, Amount = card });
        foreach (var l in lines)
            sale.Lines.Add(new StoreSaleLine { StoreProductId = l.Product, ProductName = $"P{l.Product}", Quantity = l.Qty, UnitPrice = l.Total / l.Qty, LineTotal = l.Total, UnitCost = l.Cost });
        _db.StoreSales.Add(sale);
        _db.SaveChanges();
    }

    // ---- sales report ----

    private GetStoreSalesReportQueryHandler Sales() => new(_reports, _store, _user, _access);

    private static GetStoreSalesReportQuery Q(int? restaurant = null, int? cashier = null, int? category = null, int? product = null, bool unsold = false)
        => new(Day, Day, restaurant, null, cashier, category, product, unsold);

    private void SeedSales()
    {
        Sale(1, 1, 7, total: 10m, cash: 20m, card: 0m, change: 10m, lines: new[] { (1, 4m, 8m, 1m), (2, 2m, 2m, 0.4m) });   // net 10, cost 4.8
        Sale(2, 2, 8, total: 6m, cash: 0m, card: 6m, lines: new[] { (1, 3m, 6m, 1m) });                                      // cost 3
        Sale(3, 1, 7, total: 50m, cash: 50m, card: 0m, lines: new[] { (1, 1m, 50m, 1m) }, status: StoreSaleStatus.Cancelled);
        Sale(4, 1, 7, total: 99m, cash: 99m, card: 0m, lines: new[] { (1, 1m, 99m, 1m) }, at: Noon.AddDays(-5));            // outside the period
    }

    [Fact]
    public async Task The_sales_report_totals_the_completed_sales_their_cost_the_average_receipt_and_the_cancelled_ones()
    {
        SeedSales();

        var r = await Sales().Handle(Q(), default);

        Assert.Equal((2, 16m, 8m, 8.2m), (r.SalesCount, r.NetSales, r.AverageReceipt, r.Profit));
        Assert.Equal(7.8m, r.CostOfGoods);                                 // 4 + 0.8 + 3
        Assert.Equal((1, 50m), (r.CancelledCount, r.CancelledTotal));
    }

    [Fact]
    public async Task The_sales_report_groups_by_product_category_cashier_till_and_payment_with_cash_net_of_change()
    {
        SeedSales();

        var r = await Sales().Handle(Q(), default);

        Assert.Equal(new[] { "P1", "P2" }, r.ByProduct.Select(p => p.Name).ToArray());               // biggest amount first
        Assert.Equal((14m, 7m, 7m), (r.ByProduct[0].Amount, r.ByProduct[0].Cost, r.ByProduct[0].Profit));
        Assert.Equal(new[] { "Süd", "Kateqoriyasız" }, r.ByCategory.Select(c => c.Name).ToArray());
        Assert.Equal(new[] { "K1", "K2" }, r.ByRegister.Select(x => x.Name).OrderBy(n => n).ToArray());
        Assert.Equal(2, r.ByCashier.Count);
        var cash = r.ByPayment.Single(p => p.Name == "Cash");
        Assert.Equal(10m, cash.Amount);                                    // 20 handed over − 10 change
        Assert.Equal(6m, r.ByPayment.Single(p => p.Name == "Card").Amount);
        Assert.Single(r.ByDay);
        Assert.Equal("2026-11-15", r.ByDay[0].Key);
    }

    [Fact]
    public async Task Returns_reduce_the_net_and_the_profit_and_returned_goods_that_can_be_resold_give_their_cost_back()
    {
        SeedSales();
        _db.StoreSaleReturns.Add(new StoreSaleReturn
        {
            CompanyId = Company, StoreSaleId = 1, RestaurantId = 1, WarehouseId = 1, StoreCashRegisterId = 1, StoreCashShiftId = 1, DocumentNo = "R-1", Reason = "r",
            TotalAmount = 4m, RefundAmount = 4m, CreatedAtUtc = Noon.AddHours(1),
            Lines = { new StoreSaleReturnLine { StoreProductId = 1, ProductName = "P1", Quantity = 2m, UnitCost = 1m, Amount = 4m, Condition = StoreReturnCondition.Sellable } },
        });
        _db.SaveChanges();

        var r = await Sales().Handle(Q(), default);

        Assert.Equal((1, 4m, 12m), (r.ReturnsCount, r.ReturnsTotal, r.NetAfterReturns));
        Assert.Equal(2m, r.ReturnedCost);
        Assert.Equal(12m - (7.8m - 2m), r.Profit);
    }

    [Fact]
    public async Task A_product_or_category_filter_counts_only_the_matching_lines_and_leaves_returns_out()
    {
        SeedSales();

        var byProduct = await Sales().Handle(Q(product: 2), default);
        var byCategory = await Sales().Handle(Q(category: 1), default);

        Assert.Equal((2m, 0.4m * 2), (byProduct.NetSales, byProduct.CostOfGoods));
        Assert.Equal(14m, byCategory.NetSales);
        Assert.Equal(0, byProduct.ReturnsCount);
    }

    [Fact]
    public async Task The_sales_report_can_be_limited_to_a_branch_or_cashier_and_a_limited_user_sees_only_their_branch()
    {
        SeedSales();

        Assert.Equal(10m, (await Sales().Handle(Q(restaurant: 1), default)).NetSales);
        Assert.Equal(6m, (await Sales().Handle(Q(cashier: 8), default)).NetSales);

        _db.StoreUserBranches.Add(new StoreUserBranch { CompanyId = Company, UserId = 7, RestaurantId = 2 });
        _db.SaveChanges();
        var fresh = new GetStoreSalesReportQueryHandler(_reports, _store, _user, new StoreAccessService(new StoreAccessRepository(_db), _user));   // the branch limits are read once per request
        Assert.Equal(6m, (await fresh.Handle(Q(), default)).NetSales);
    }

    [Fact]
    public async Task Unsold_products_are_listed_only_when_asked_with_their_stock()
    {
        SeedSales();
        _db.StoreStockBalances.Add(new StoreStockBalance { CompanyId = Company, WarehouseId = 1, StoreProductId = 3, Quantity = 12 });
        _db.SaveChanges();

        Assert.Empty((await Sales().Handle(Q(), default)).Unsold);
        var unsold = (await Sales().Handle(Q(unsold: true), default)).Unsold;

        var item = Assert.Single(unsold);
        Assert.Equal(("Satılmayan", 12m), (item.ProductName, item.Stock));
    }

    [Fact]
    public async Task A_period_with_no_sales_is_an_empty_report_not_an_error()
    {
        var r = await Sales().Handle(Q(), default);

        Assert.Equal((0, 0m, 0m, 0m), (r.SalesCount, r.NetSales, r.AverageReceipt, r.Profit));
        Assert.Empty(r.ByProduct);
    }

    // ---- stock report ----

    private GetStoreStockReportQueryHandler StockReport() => new(_reports, _store, _user, _access);

    private void SeedStock()
    {
        _db.StoreStockBalances.Add(new StoreStockBalance { CompanyId = Company, WarehouseId = 1, StoreProductId = 1, Quantity = 4 });     // low (min 5)
        _db.StoreStockBalances.Add(new StoreStockBalance { CompanyId = Company, WarehouseId = 1, StoreProductId = 2, Quantity = 30 });
        _db.StoreStockBalances.Add(new StoreStockBalance { CompanyId = Company, WarehouseId = 2, StoreProductId = 1, Quantity = 20 });
        _db.StoreStockBalances.Add(new StoreStockBalance { CompanyId = Company, WarehouseId = 2, StoreProductId = 3, Quantity = 0 });     // min 0: not "low"
        _db.SaveChanges();
    }

    [Fact]
    public async Task The_stock_report_values_the_stock_lists_what_is_below_minimum_and_totals_per_warehouse()
    {
        SeedStock();

        var r = await StockReport().Handle(new GetStoreStockReportQuery(Day, Day, null, null), default);

        Assert.Equal(4m + 12m + 20m + 0m, r.TotalValue);
        Assert.Equal(1, r.LowStockCount);
        Assert.Equal(new[] { 1 }, r.BelowMinimum.Select(b => b.ProductId).ToArray());
        Assert.Equal(new[] { "A2", "A1" }.OrderBy(x => x), r.ByWarehouse.Select(w => w.Name).OrderBy(x => x));
        Assert.Equal(16m, r.ByWarehouse.Single(w => w.Name == "A1").Amount);
    }

    [Fact]
    public async Task The_stock_report_filters_by_warehouse_and_category_and_summarizes_the_movements_of_the_period_by_type()
    {
        SeedStock();
        _db.StoreStockMovements.Add(new StoreStockMovement { CompanyId = Company, WarehouseId = 1, StoreProductId = 1, Type = StoreStockMovementType.Purchase, Quantity = 10, UnitCost = 1m, CreatedAtUtc = Noon });
        _db.StoreStockMovements.Add(new StoreStockMovement { CompanyId = Company, WarehouseId = 1, StoreProductId = 1, Type = StoreStockMovementType.Purchase, Quantity = 5, UnitCost = 2m, CreatedAtUtc = Noon });
        _db.StoreStockMovements.Add(new StoreStockMovement { CompanyId = Company, WarehouseId = 1, StoreProductId = 2, Type = StoreStockMovementType.Sale, Quantity = -3, UnitCost = 0.4m, CreatedAtUtc = Noon });
        _db.StoreStockMovements.Add(new StoreStockMovement { CompanyId = Company, WarehouseId = 1, StoreProductId = 1, Type = StoreStockMovementType.Purchase, Quantity = 99, UnitCost = 1m, CreatedAtUtc = Noon.AddDays(-9) });
        _db.SaveChanges();

        var r = await StockReport().Handle(new GetStoreStockReportQuery(Day, Day, 1, 1), default);

        Assert.Equal(new[] { 1 }, r.Rows.Select(x => x.ProductId).ToArray());                          // warehouse 1, category "Süd"
        var purchases = r.MovementsByType.Single(m => m.Name == "Purchase");
        Assert.Equal((2, 15m, 20m), (purchases.Count, purchases.Quantity, purchases.Amount));
        Assert.Equal(-3m, r.MovementsByType.Single(m => m.Name == "Sale").Quantity);
    }

    [Fact]
    public async Task A_limited_user_cannot_ask_for_another_branchs_warehouse_in_the_stock_report()
    {
        SeedStock();
        _db.StoreUserBranches.Add(new StoreUserBranch { CompanyId = Company, UserId = 7, RestaurantId = 2 });
        _db.SaveChanges();

        await Assert.ThrowsAsync<BadRequestException>(() => StockReport().Handle(new GetStoreStockReportQuery(Day, Day, 1, null), default));
        var own = await StockReport().Handle(new GetStoreStockReportQuery(Day, Day, null, null), default);
        Assert.All(own.Rows, r => Assert.Equal(2, r.WarehouseId));
    }

    // ---- stock summary ----

    private GetStoreStockSummaryQueryHandler Summary() => new(_reports, _user, _access);

    [Fact]
    public async Task The_stock_summary_gives_opening_in_out_closing_and_sale_value_per_product_and_warehouse()
    {
        void M(int wh, int product, decimal qty, decimal cost, DateTime at) =>
            _db.StoreStockMovements.Add(new StoreStockMovement { CompanyId = Company, WarehouseId = wh, StoreProductId = product, Type = qty > 0 ? StoreStockMovementType.Purchase : StoreStockMovementType.Sale, Quantity = qty, UnitCost = cost, CreatedAtUtc = at });
        M(1, 1, 10, 1m, Noon.AddDays(-9));      // opening 10 @1
        M(1, 1, 5, 2m, Noon);                   // in 5 @2
        M(1, 1, -4, 1m, Noon.AddHours(1));      // out 4 @1
        M(1, 2, 7, 0.4m, Noon.AddDays(10));     // after the period: ignored
        M(2, 2, 3, 0.4m, Noon);
        _db.SaveChanges();

        var s = await Summary().Handle(new GetStoreStockSummaryQuery(Day, Day, null, null), default);

        var a1 = s.Warehouses.Single(w => w.WarehouseName == "A1");
        var milk = Assert.Single(a1.Rows);
        Assert.Equal((10m, 5m, 4m, 11m), (milk.OpeningQty, milk.InQty, milk.OutQty, milk.ClosingQty));
        Assert.Equal((10m, 10m, 4m, 16m), (milk.OpeningValue, milk.InValue, milk.OutValue, milk.ClosingValue));
        Assert.Equal(22m, milk.SaleAmount);                                  // 11 × sale price 2
        Assert.Equal(2, s.Warehouses.Count);
        Assert.Equal(14m, s.Total.ClosingQty);                               // 11 + 3
    }

    [Fact]
    public async Task The_stock_summary_leaves_out_products_with_no_movement_and_filters_by_warehouse()
    {
        _db.StoreStockMovements.Add(new StoreStockMovement { CompanyId = Company, WarehouseId = 1, StoreProductId = 1, Type = StoreStockMovementType.Purchase, Quantity = 5, UnitCost = 1m, CreatedAtUtc = Noon });
        _db.StoreStockMovements.Add(new StoreStockMovement { CompanyId = Company, WarehouseId = 2, StoreProductId = 2, Type = StoreStockMovementType.Purchase, Quantity = 1, UnitCost = 1m, CreatedAtUtc = Noon });
        _db.SaveChanges();

        var one = await Summary().Handle(new GetStoreStockSummaryQuery(Day, Day, 1, null), default);

        Assert.Equal(new[] { "A1" }, one.Warehouses.Select(w => w.WarehouseName).ToArray());
        Assert.Equal(5m, one.Total.InQty);
        Assert.Empty((await Summary().Handle(new GetStoreStockSummaryQuery(Day.AddYears(-5), Day.AddYears(-5), null, null), default)).Warehouses);
    }
}
