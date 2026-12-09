using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.StoreMode.Access;
using Application.StoreMode.Cash.Queries.GetStoreCashOrders;
using Application.StoreMode.Cash.Queries.GetStoreShiftReport;
using Application.StoreMode.Reports.Queries.GetStoreCashSummary;
using Domain.Entities;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>The money views of the store: the X / Z report of a shift, the cash summary per till and the cash orders (money in and out).</summary>
public class StoreCashQueriesTests
{
    private const int Company = 1;
    private static readonly DateTime Noon = new(2026, 11, 15, 12, 0, 0, DateTimeKind.Utc);

    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly StoreRepository _store;
    private readonly StoreCustomerRepository _customers;
    private readonly StoreTradeRepository _trade;
    private readonly StoreReportRepository _reports;
    private readonly StoreAccessService _access;

    public StoreCashQueriesTests()
    {
        _user.UserId.Returns(7);
        _user.CompanyId.Returns(Company);
        _store = new StoreRepository(_db);
        _customers = new StoreCustomerRepository(_db);
        _trade = new StoreTradeRepository(_db);
        _reports = new StoreReportRepository(_db);
        _access = new StoreAccessService(new StoreAccessRepository(_db), _user);

        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = Company, Name = "Mərkəz" });
        _db.Restaurants.Add(new Restaurant { Id = 2, CompanyId = Company, Name = "Sahil" });
        _db.Warehouses.Add(new Domain.Entities.Warehouse { Id = 1, CompanyId = Company, RestaurantId = 1, Name = "A1" });
        _db.Warehouses.Add(new Domain.Entities.Warehouse { Id = 2, CompanyId = Company, RestaurantId = 2, Name = "A2" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 1, CompanyId = Company, RestaurantId = 1, WarehouseId = 1, Name = "K1" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 2, CompanyId = Company, RestaurantId = 2, WarehouseId = 2, Name = "K2" });
        _db.StoreCustomers.Add(new StoreCustomer { Id = 1, CompanyId = Company, Code = "C001", Name = "Əli" });
        _db.StoreCustomers.Add(new StoreCustomer { Id = 2, CompanyId = Company, Code = "C002", Name = "Aygün" });
        _db.StoreSuppliers.Add(new StoreSupplier { Id = 1, CompanyId = Company, Name = "Təchizatçı" });
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 1, CompanyId = Company, StoreCashRegisterId = 1, RestaurantId = 1, CashierUserId = 7, OpeningCash = 100m, OpenedAtUtc = Noon.AddHours(-3) });
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 2, CompanyId = Company, StoreCashRegisterId = 2, RestaurantId = 2, CashierUserId = 8, OpeningCash = 50m, OpenedAtUtc = Noon.AddHours(-3) });
        _db.SaveChanges();
    }

    private void Sale(int id, int shift, int register, decimal total, decimal cash, decimal card, decimal change = 0m, StoreSaleStatus status = StoreSaleStatus.Completed, DateTime? at = null)
    {
        var sale = new StoreSale
        {
            Id = id, CompanyId = Company, DocumentNo = $"S-{id}", RestaurantId = register, WarehouseId = register, StoreCashRegisterId = register, StoreCashShiftId = shift,
            Status = status, SubTotal = total + 1m, DiscountTotal = 1m, Total = total, VatTotal = 0.5m, ChangeAmount = change, CreatedAtUtc = at ?? Noon,
        };
        if (cash > 0) sale.Payments.Add(new StoreSalePayment { Method = StorePaymentMethod.Cash, Amount = cash });
        if (card > 0) sale.Payments.Add(new StoreSalePayment { Method = StorePaymentMethod.Card, Amount = card });
        _db.StoreSales.Add(sale);
        _db.SaveChanges();
    }

    // ---- shift report ----

    private GetStoreShiftReportQueryHandler Report() => new(_store, _customers, _user);

    [Fact]
    public async Task The_shift_report_counts_completed_sales_cancelled_ones_payments_and_the_cash_that_should_be_in_the_till()
    {
        Sale(1, 1, 1, total: 30m, cash: 50m, card: 0m, change: 20m);        // cash kept: 30
        Sale(2, 1, 1, total: 20m, cash: 0m, card: 20m);
        Sale(3, 1, 1, total: 99m, cash: 99m, card: 0m, status: StoreSaleStatus.Cancelled);
        _db.StoreCashMovements.Add(new StoreCashMovement { CompanyId = Company, StoreCashShiftId = 1, Type = StoreCashMovementType.In, Amount = 40m, Reason = "qoyuldu" });
        _db.StoreCashMovements.Add(new StoreCashMovement { CompanyId = Company, StoreCashShiftId = 1, Type = StoreCashMovementType.Out, Amount = 15m, Reason = "çıxarıldı" });
        _db.StoreSaleReturns.Add(new StoreSaleReturn { CompanyId = Company, StoreSaleId = 1, StoreCashRegisterId = 1, StoreCashShiftId = 1, DocumentNo = "R-1", Reason = "r", TotalAmount = 10m, RefundAmount = 10m, RefundMethod = StorePaymentMethod.Cash });
        _db.StoreCustomerPayments.Add(new StoreCustomerPayment { CompanyId = Company, StoreCustomerId = 1, DocumentNo = "CP-1", Amount = 25m, Method = StorePaymentMethod.Cash, StoreCashShiftId = 1 });
        _db.StoreCustomerPayments.Add(new StoreCustomerPayment { CompanyId = Company, StoreCustomerId = 1, DocumentNo = "CP-2", Amount = 70m, Method = StorePaymentMethod.Cash, StoreCashShiftId = 1, ReversedAtUtc = Noon });   // reversed: not counted
        _db.SaveChanges();

        var r = await Report().Handle(new GetStoreShiftReportQuery(1), default);

        Assert.Equal((2, 1, 99m), (r.SalesCount, r.CancelledCount, r.CancelledTotal));
        Assert.Equal((52m, 2m, 50m, 1m), (r.GrossSales, r.Discounts, r.NetSales, r.Vat));
        Assert.Equal((30m, 20m), (r.Payments.Single(p => p.Method == StorePaymentMethod.Cash).Amount, r.Payments.Single(p => p.Method == StorePaymentMethod.Card).Amount));
        Assert.Equal((40m, 15m, 10m, 25m, 1), (r.CashIn, r.CashOut, r.CashRefunds, r.CustomerPaymentsCash, r.ReturnsCount));
        Assert.Equal(100m + 30m + 25m + 40m - 15m - 10m, r.ExpectedCash);
        Assert.False(r.IsFinal);
    }

    [Fact]
    public async Task A_closed_shift_report_is_final_and_a_foreign_or_missing_shift_is_not_found()
    {
        _db.StoreCashShifts.Single(s => s.Id == 1).Status = StoreShiftStatus.Closed;
        _db.SaveChanges();
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 9, CompanyId = 2, StoreCashRegisterId = 1, RestaurantId = 1, CashierUserId = 1 });
        _db.SaveChanges();

        Assert.True((await Report().Handle(new GetStoreShiftReportQuery(1), default)).IsFinal);
        await Assert.ThrowsAsync<NotFoundException>(() => Report().Handle(new GetStoreShiftReportQuery(9), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Report().Handle(new GetStoreShiftReportQuery(99), default));
    }

    // ---- cash summary ----

    private GetStoreCashSummaryQueryHandler Summary() => new(_reports, _user, _access);

    [Fact]
    public async Task The_cash_summary_gives_each_till_its_opening_income_outcome_and_closing_and_a_total()
    {
        Sale(1, 1, 1, total: 10m, cash: 10m, card: 0m, at: Noon.AddDays(-5));      // before the period: part of the opening
        Sale(2, 1, 1, total: 30m, cash: 50m, card: 0m, change: 20m, at: Noon);    // +30
        _db.StoreCashMovements.Add(new StoreCashMovement { CompanyId = Company, StoreCashShiftId = 1, Type = StoreCashMovementType.Out, Amount = 5m, Reason = "x", CreatedAtUtc = Noon.AddHours(1) });
        _db.StoreSaleReturns.Add(new StoreSaleReturn { CompanyId = Company, StoreSaleId = 2, StoreCashRegisterId = 1, StoreCashShiftId = 1, DocumentNo = "R", Reason = "r", RefundAmount = 4m, RefundMethod = StorePaymentMethod.Cash, CreatedAtUtc = Noon.AddHours(2) });
        _db.SaveChanges();

        var s = await Summary().Handle(new GetStoreCashSummaryQuery(new DateTime(2026, 11, 15), new DateTime(2026, 11, 15)), default);

        var k1 = s.Registers.Single(r => r.RegisterName == "K1");
        Assert.Equal((10m, 130m, 9m, 131m), (k1.Opening, k1.Income, k1.Outcome, k1.Closing));      // opening: the old sale; income: the 100 float counted in when the shift opened plus 30
        var k2 = s.Registers.Single(r => r.RegisterName == "K2");
        Assert.Equal((0m, 50m, 0m, 50m), (k2.Opening, k2.Income, k2.Outcome, k2.Closing));
        Assert.Equal((10m, 180m, 9m, 181m), (s.Total.Opening, s.Total.Income, s.Total.Outcome, s.Total.Closing));
    }

    [Fact]
    public async Task A_user_limited_to_a_branch_sees_only_that_branchs_tills_in_the_cash_summary()
    {
        _db.StoreUserBranches.Add(new StoreUserBranch { CompanyId = Company, UserId = 7, RestaurantId = 2 });
        _db.SaveChanges();

        var s = await Summary().Handle(new GetStoreCashSummaryQuery(new DateTime(2026, 11, 15), new DateTime(2026, 11, 15)), default);

        Assert.Equal(new[] { "K2" }, s.Registers.Select(r => r.RegisterName).ToArray());
    }

    // ---- cash orders ----

    private GetStoreCashOrdersQueryHandler Orders() => new(_customers, _trade, _store, _user);

    private void SeedOrders()
    {
        _db.StoreCustomerPayments.Add(new StoreCustomerPayment { Id = 1, CompanyId = Company, StoreCustomerId = 1, DocumentNo = "MH-001", Amount = 40m, StoreCashShiftId = 1, CreatedAtUtc = Noon, CreatedByUserId = 7 });
        _db.StoreCustomerPayments.Add(new StoreCustomerPayment { Id = 2, CompanyId = Company, StoreCustomerId = 2, DocumentNo = "MH-002", Amount = 15m, StoreCashShiftId = 2, CreatedAtUtc = Noon.AddHours(1) });
        _db.StoreCustomerPayments.Add(new StoreCustomerPayment { Id = 3, CompanyId = Company, StoreCustomerId = 1, DocumentNo = "MH-003", Amount = 99m, StoreCashShiftId = 1, CreatedAtUtc = Noon.AddHours(2), ReversedAtUtc = Noon.AddHours(3), ReverseReason = "səhv" });
        _db.StoreSupplierPayments.Add(new StoreSupplierPayment { Id = 1, CompanyId = Company, StoreSupplierId = 1, DocumentNo = "MX-001", Amount = 200m, PaymentDate = Noon.AddHours(4) });
        _db.StoreSupplierPayments.Add(new StoreSupplierPayment { Id = 2, CompanyId = 2, StoreSupplierId = 1, DocumentNo = "MX-X", Amount = 5m, PaymentDate = Noon });
        _db.SaveChanges();
    }

    [Fact]
    public async Task Cash_orders_are_receipts_from_customers_and_payments_to_suppliers_newest_first_with_totals_that_skip_reversed_ones()
    {
        SeedOrders();

        var all = await Orders().Handle(new GetStoreCashOrdersQuery(null, null, null, null, null, null), default);

        Assert.Equal(new[] { "MX-001", "MH-003", "MH-002", "MH-001" }, all.Items.Select(i => i.DocumentNo).ToArray());
        Assert.Equal((55m, 200m), (all.TotalIn, all.TotalOut));
        var first = all.Items.Single(i => i.DocumentNo == "MH-001");
        Assert.Equal(("in", "Əli", "K1"), (first.Kind, first.PartyName, first.RegisterName));
        Assert.Equal("səhv", all.Items.Single(i => i.DocumentNo == "MH-003").ReverseReason);
    }

    [Fact]
    public async Task Cash_orders_filter_by_kind_party_till_code_and_reversal()
    {
        SeedOrders();

        Assert.All((await Orders().Handle(new GetStoreCashOrdersQuery("in", null, null, null, null, null), default)).Items, i => Assert.Equal("in", i.Kind));
        Assert.Equal(new[] { "MX-001" }, (await Orders().Handle(new GetStoreCashOrdersQuery("OUT", null, null, null, null, null), default)).Items.Select(i => i.DocumentNo).ToArray());
        Assert.Equal(new[] { "MH-003", "MH-001" }, (await Orders().Handle(new GetStoreCashOrdersQuery("in", null, null, null, 1, null), default)).Items.Select(i => i.DocumentNo).ToArray());
        Assert.Equal(new[] { "MH-002" }, (await Orders().Handle(new GetStoreCashOrdersQuery(null, null, null, 2, null, null), default)).Items.Select(i => i.DocumentNo).ToArray());   // a till filter leaves supplier payments out
        Assert.Equal(new[] { "MH-002" }, (await Orders().Handle(new GetStoreCashOrdersQuery(null, null, null, null, null, " mh-002 "), default)).Items.Select(i => i.DocumentNo).ToArray());
        Assert.DoesNotContain(
            (await Orders().Handle(new GetStoreCashOrdersQuery(null, null, null, null, null, null, IncludeReversed: false), default)).Items, i => i.IsReversed);
    }

    [Fact]
    public async Task A_cash_order_kind_that_is_neither_in_nor_out_is_refused()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Orders().Handle(new GetStoreCashOrdersQuery("sideways", null, null, null, null, null), default));
    }

    [Fact]
    public async Task The_author_of_a_cash_order_is_shown_by_name_when_known()
    {
        SeedOrders();

        var all = await Orders().Handle(new GetStoreCashOrdersQuery(null, null, null, null, null, null), default);

        Assert.Null(all.Items.Single(i => i.DocumentNo == "MH-002").AuthorName);     // no author recorded
    }
}
