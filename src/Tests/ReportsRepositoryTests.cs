using Application.Reports.Dtos;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Persistence.Repositories;
using Xunit;

namespace Tests;

/// <summary>The business report: the numbers the owner reads at the end of the day must add up and stay inside the company, window and branch.</summary>
public class ReportsRepositoryTests
{
    private const int Company = 1;
    private static readonly DateTime Noon = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly ReportWindow Today = new(Noon.Date, Noon.Date.AddDays(1), Noon.Date, Noon.Date.AddDays(1));

    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly ReportsRepository _repo;
    private int _next = 1;

    public ReportsRepositoryTests()
    {
        _repo = new ReportsRepository(_db);
        _db.RestaurantTables.Add(new RestaurantTable { Id = 1, CompanyId = Company, RestaurantId = 1, Name = "Masa 1", Capacity = 4 });
        _db.RestaurantTables.Add(new RestaurantTable { Id = 2, CompanyId = Company, RestaurantId = 1, Name = "Götür", Capacity = 1, Type = RestaurantTableType.TakeAway });
        _db.RestaurantTables.Add(new RestaurantTable { Id = 3, CompanyId = Company, RestaurantId = 1, Name = "Çatdırılma", Capacity = 1, Type = RestaurantTableType.Delivery });
        _db.RestaurantTables.Add(new RestaurantTable { Id = 4, CompanyId = Company, RestaurantId = 2, Name = "Sahil 1", Capacity = 4 });
        _db.Employees.Add(new Employee { Id = 1, CompanyId = Company, FirstName = "Əli", LastName = "Vəliyev" });   // a bill always has its waiter
        _db.SaveChanges();
    }

    private Order Paid(decimal total, int tableId = 1, PaymentMethod? method = PaymentMethod.Cash, int company = Company,
        int restaurant = 1, DateTime? paidAt = null, decimal discount = 0)
    {
        var o = new Order
        {
            Id = _next++, CompanyId = company, OrderNumber = $"O-{_next}", RestaurantId = restaurant, TableId = tableId, WaiterId = 1,
            Status = OrderStatus.Paid, IsPaid = true, PaidAt = paidAt ?? Noon, OpenedAt = Noon.AddHours(-1),
            TotalAmount = total, DiscountAmount = discount, PaymentMethod = method,
        };
        _db.Orders.Add(o);
        _db.SaveChanges();
        return o;
    }

    private Order Open(decimal total, int tableId = 1, OrderStatus status = OrderStatus.Open)
    {
        var o = new Order
        {
            Id = _next++, CompanyId = Company, OrderNumber = $"O-{_next}", RestaurantId = 1, TableId = tableId, WaiterId = 1,
            Status = status, OpenedAt = Noon, TotalAmount = total,
        };
        _db.Orders.Add(o);
        _db.SaveChanges();
        return o;
    }

    private Task<BusinessReportResponse> Report(int? restaurant = null, Action<BusinessReportRequest>? tweak = null)
    {
        var request = new BusinessReportRequest { RestaurantId = restaurant };
        tweak?.Invoke(request);
        return _repo.GetBusinessReportAsync(Company, request, Today, default);
    }

    [Fact]
    public async Task Sales_are_split_into_table_counter_and_package()
    {
        Paid(100, tableId: 1);
        Paid(30, tableId: 2);
        Paid(20, tableId: 3);

        var r = await Report();

        Assert.Equal((100m, 30m, 20m, 150m), (r.Sales.Table, r.Sales.Counter, r.Sales.Package, r.Sales.Total));
        Assert.Equal(3, r.Summary.CheckCount);
    }

    [Fact]
    public async Task Only_this_companys_orders_inside_the_window_and_branch_count()
    {
        Paid(100);
        Paid(500, company: 2);                                       // another company
        Paid(700, paidAt: Noon.AddDays(-1));                         // yesterday
        Paid(900, paidAt: Today.ToUtc);                              // the end is exclusive
        Paid(40, tableId: 4, restaurant: 2);                         // another branch

        Assert.Equal(140m, (await Report()).Sales.Total);
        Assert.Equal(40m, (await Report(restaurant: 2)).Sales.Total);
        Assert.Equal(100m, (await Report(restaurant: 1)).Sales.Total);
    }

    [Fact]
    public async Task Open_bills_are_counted_apart_and_drafts_and_cancelled_ones_are_left_out()
    {
        Paid(100);
        Open(60);
        Open(10, status: OrderStatus.Draft);
        Open(10, status: OrderStatus.Cancelled);

        var r = await Report();

        Assert.Equal((1, 1, 60m), (r.Summary.CheckCount, r.Summary.OpenCheckCount, r.Summary.OpenCheckAmount));
        Assert.Equal(160m, r.Sales.Total);
        Assert.Single(r.OpenChecks!);
    }

    [Fact]
    public async Task Income_follows_the_payments_of_each_bill_cash_card_and_parts()
    {
        Paid(50, method: PaymentMethod.Cash);
        Paid(70, method: PaymentMethod.Card);
        var split = Paid(100, method: PaymentMethod.Cash);
        _db.OrderPayments.Add(new OrderPayment { CompanyId = Company, OrderId = split.Id, Method = PaymentMethod.Cash, Amount = 40 });
        _db.OrderPayments.Add(new OrderPayment { CompanyId = Company, OrderId = split.Id, Method = PaymentMethod.Card, Amount = 60, ServiceChargeAmount = 6 });
        await _db.SaveChangesAsync();

        var r = await Report();

        Assert.Equal(90m, r.Income.Cash);                            // 50 + 40
        Assert.Equal(136m, r.Income.Bank);                           // 70 + 60 + 6 service charge
        Assert.Equal(r.Income.Cash + r.Income.Bank, r.Income.Total);
    }

    [Fact]
    public async Task Card_money_is_grouped_by_bank_and_unnamed_banks_are_shown_apart()
    {
        _db.Counterparties.Add(new Counterparty { Id = 9, CompanyId = Company, Name = "Kapital Bank" });
        await _db.SaveChangesAsync();
        var named = Paid(80, method: PaymentMethod.Card);
        named.BankCounterpartyId = 9;
        Paid(20, method: PaymentMethod.Card);
        await _db.SaveChangesAsync();

        var banks = (await Report()).Income.BankBreakdown;

        Assert.Equal(new[] { ("Kapital Bank", 80m), ("Bank göstərilməyib", 20m) }, banks.Select(b => (b.BankName, b.Amount)).ToArray());
    }

    [Fact]
    public async Task The_cash_left_is_sales_plus_paid_in_minus_paid_out_and_cash_returns()
    {
        Paid(200, method: PaymentMethod.Cash);
        _db.CashMovements.Add(new CashMovement { CompanyId = Company, RestaurantId = 1, Type = CashMovementType.Deposit, Amount = 50, CreatedAtUtc = Noon });
        _db.CashMovements.Add(new CashMovement { CompanyId = Company, RestaurantId = 1, Type = CashMovementType.Withdrawal, Amount = 30, Reason = "Su", CreatedAtUtc = Noon });
        _db.CashMovements.Add(new CashMovement { CompanyId = Company, RestaurantId = 1, Type = CashMovementType.Withdrawal, Amount = 999, CreatedAtUtc = Noon.AddDays(-2) });
        _db.SaleReturns.Add(new SaleReturn { ReturnNumber = Guid.NewGuid().ToString("N"), CompanyId = Company, RestaurantId = 1, PaymentMethod = PaymentMethod.Cash, TotalAmount = 20, CreatedAtUtc = Noon });
        _db.SaleReturns.Add(new SaleReturn { ReturnNumber = Guid.NewGuid().ToString("N"), CompanyId = Company, RestaurantId = 1, PaymentMethod = PaymentMethod.Card, TotalAmount = 77, CreatedAtUtc = Noon });
        await _db.SaveChangesAsync();

        var r = await Report();

        Assert.Equal((50m, 30m, 20m), (r.Income.CashIn, r.Income.CashOut, r.Income.CashReturns));
        Assert.Equal(200m + 50m - 30m - 20m, r.Income.CashRemaining);
        Assert.Equal(30m, r.Summary.Expenses);
        Assert.Equal("Su", Assert.Single(r.Expenses!).Reason);
    }

    [Fact]
    public async Task Product_sales_carry_their_share_of_the_revenue()
    {
        _db.MenuCategories.Add(new MenuCategory { Id = 1, CompanyId = Company, Name = "Əsas" });
        _db.MenuItems.Add(new MenuItem { Id = 1, CompanyId = Company, Name = "Kabab", MenuCategoryId = 1 });
        _db.MenuItems.Add(new MenuItem { Id = 2, CompanyId = Company, Name = "Çay", MenuCategoryId = 1 });
        var order = Paid(100);
        _db.OrderLines.Add(new OrderLine { CompanyId = Company, OrderId = order.Id, MenuItemId = 1, Quantity = 3, LineTotal = 75 });
        _db.OrderLines.Add(new OrderLine { CompanyId = Company, OrderId = order.Id, MenuItemId = 2, Quantity = 5, LineTotal = 25 });
        _db.OrderLines.Add(new OrderLine { CompanyId = Company, OrderId = order.Id, MenuItemId = 2, Quantity = 9, LineTotal = 999, Status = OrderLineStatus.Cancelled });
        await _db.SaveChangesAsync();

        var r = await Report();

        Assert.Equal(new[] { ("Kabab", 3, 75m, 75m), ("Çay", 5, 25m, 25m) },
            r.ProductSales!.Select(p => (p.Name, p.Quantity, p.Revenue, p.Percent)).ToArray());
        var category = Assert.Single(r.ProductSalesByCategory!);
        Assert.Equal((100m, 100m), (category.Revenue, category.Percent));
    }

    [Fact]
    public async Task Gifts_are_valued_and_cancelled_gifts_are_ignored()
    {
        _db.MenuCategories.Add(new MenuCategory { Id = 1, CompanyId = Company, Name = "Əsas" });
        _db.MenuItems.Add(new MenuItem { Id = 1, CompanyId = Company, Name = "Kabab", MenuCategoryId = 1 });
        var order = Paid(100);
        _db.OrderLines.Add(new OrderLine { CompanyId = Company, OrderId = order.Id, MenuItemId = 1, Quantity = 2, UnitPrice = 12, IsGift = true });
        _db.OrderLines.Add(new OrderLine { CompanyId = Company, OrderId = order.Id, MenuItemId = 1, Quantity = 1, UnitPrice = 50, IsGift = true, Status = OrderLineStatus.Cancelled });
        await _db.SaveChangesAsync();

        var r = await Report(tweak: q => q.Gifts = true);

        Assert.Equal(24m, r.Sales.Gift);
        Assert.Equal(1, r.Summary.GiftCount);
        Assert.Equal(24m, Assert.Single(r.Gifts!).Value);
    }

    [Fact]
    public async Task Sections_that_were_not_asked_for_are_left_empty()
    {
        Paid(100);

        var r = await Report(tweak: q => { q.ProductSales = false; q.ProductSalesByCategory = false; q.CounterpartyDetails = false;
            q.Expenses = false; q.OpenChecks = false; q.StockOperations = false; q.StockBalance = false; });

        Assert.Null(r.ProductSales);
        Assert.Null(r.OpenChecks);
        Assert.Null(r.StockBalance);
        Assert.Null(r.TableSales);
    }

    [Fact]
    public async Task Table_sales_group_the_bills_by_table_and_show_how_each_was_paid()
    {
        Paid(100, tableId: 1, method: PaymentMethod.Cash);
        Paid(60, tableId: 1, method: PaymentMethod.Card);
        Paid(30, tableId: 2);                                         // counter: not a table sale

        var tables = (await Report(tweak: q => q.TableSales = true)).TableSales!;

        var table = Assert.Single(tables);
        Assert.Equal((2, 160m), (table.OrderCount, table.Revenue));
        Assert.Equal(new[] { "Cash", "Card" }, table.Sessions.Select(s => s.PaymentMethod).ToArray());
    }
}
