using System.Text;
using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Order.Dtos.Request;
using Application.Order.Models;
using Application.Order.Queries.ExportSalesDocuments;
using Application.Order.Queries.GetAllOrders;
using Application.Orders.Dtos;
using Application.Orders.Queries.GetAll;
using Application.Orders.Queries.GetReceipt;
using Application.Order.Queries.GetSalesDocuments;
using Application.Orders.Queries.GetById;
using Application.Orders.Queries.GetOrderCards;
using Application.Orders.Queries.GetPayments;
using Application.Orders.Queries.Receipts;
using Domain.Constants;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Persistence.Repositories;
using Xunit;

namespace Tests;

/// <summary>The order list, one order, the cards, the receipts, the payments of an order, a receipt print and the sales documents.</summary>
public class OrderQueriesTests
{
    private static readonly DateTime LocalNoon = new(2026, 11, 15, 12, 0, 0);
    private static readonly DateTime NoonUtc = BusinessTime.ToUtc(LocalNoon);
    private static readonly DateTime Day = new(2026, 11, 15);

    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private int _line = 1000;

    public OrderQueriesTests()
    {
        _user.CompanyId.Returns(1);
        _user.UserId.Returns(7);
        _user.HasPermission(AppPermissions.PosRedirectUser).Returns(true);
        _db.CompanySettings.Add(new CompanySettings { CompanyId = 1, OpeningTime = TimeSpan.Zero });   // days run midnight to midnight
        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = 1, Name = "Mərkəz", Address = "Nizami 1" });
        _db.Restaurants.Add(new Restaurant { Id = 2, CompanyId = 1, Name = "Sahil" });
        _db.RestaurantTables.Add(new RestaurantTable { Id = 1, CompanyId = 1, RestaurantId = 1, Name = "Masa 1", Capacity = 4 });
        _db.RestaurantTables.Add(new RestaurantTable { Id = 2, CompanyId = 1, RestaurantId = 2, Name = "Masa 2", Capacity = 4, Type = RestaurantTableType.Kabinet });
        _db.Employees.Add(new Employee { Id = 1, CompanyId = 1, FirstName = "Aygün", LastName = "Əliyeva", UserId = 7 });
        _db.Employees.Add(new Employee { Id = 2, CompanyId = 1, FirstName = "Rəşad", LastName = "Quliyev" });
        _db.MenuItems.Add(new MenuItem { Id = 1, CompanyId = 1, Name = "Plov", Price = 10m });
        _db.MenuItems.Add(new MenuItem { Id = 2, CompanyId = 1, Name = "Çay", Price = 2m, VatPercent = 18m });
        _db.SaveChanges();
    }

    private Order AddOrder(int id, int restaurant = 1, OrderStatus status = OrderStatus.Open, bool paid = false, decimal total = 0m,
        int waiter = 1, int company = 1, DateTime? paidAt = null, DateTime? opened = null, decimal discount = 0m, PaymentMethod? method = null,
        string? receipt = null, params (int Item, int Qty, decimal Price, OrderLineStatus Status)[] lines)
    {
        var o = new Order
        {
            Id = id, CompanyId = company, OrderNumber = $"O-{id}", Status = status, RestaurantId = restaurant, TableId = restaurant, WaiterId = waiter,
            IsPaid = paid, TotalAmount = total, PaidAt = paidAt, OpenedAt = opened ?? NoonUtc, DiscountAmount = discount, PaymentMethod = method,
            ReceiptNumber = receipt, ClosedAt = paidAt,
        };
        foreach (var l in lines)
            o.Lines.Add(new OrderLine { Id = _line++, CompanyId = company, MenuItemId = l.Item, Quantity = l.Qty, UnitPrice = l.Price, LineTotal = l.Qty * l.Price, Status = l.Status });
        _db.Orders.Add(o);
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
        return o;
    }

    private static (int, int, decimal, OrderLineStatus) L(int item, int qty, decimal price, OrderLineStatus s = OrderLineStatus.Pending) => (item, qty, price, s);

    private OrderRepository Orders() => new(_db);
    private CompanySettingsRepository Settings() => new(_db);

    // ---- the order list ----

    private GetAllOrdersQueryHandler All() => new(Orders(), Settings(), _user);

    [Fact]
    public async Task The_order_list_has_the_orders_of_the_company_with_their_branch_table_waiter_and_lines()
    {
        AddOrder(1, lines: new[] { L(1, 2, 10m), L(2, 1, 2m) }, total: 22m);
        AddOrder(2, company: 2);

        var r = Assert.Single(await All().Handle(new GetAllOrdersQuery(), default));

        Assert.Equal(("O-1", "Mərkəz", "Masa 1", "Open"), (r.OrderNumber, r.RestaurantName, r.TableName, r.Status));
        Assert.Equal(2, r.Lines.Count);
    }

    [Fact]
    public async Task The_order_list_filters_by_status_table_type_branch_and_hides_finished_orders_on_request()
    {
        AddOrder(1);
        AddOrder(2, 2, OrderStatus.Paid, paid: true);
        AddOrder(3, 2, OrderStatus.Cancelled);

        async Task<int[]> Ids(OrderListFilter f) => (await All().Handle(new GetAllOrdersQuery(f), default)).Select(x => x.Id).OrderBy(x => x).ToArray();

        Assert.Equal(new[] { 2 }, await Ids(new OrderListFilter(Statuses: new[] { OrderStatus.Paid })));
        Assert.Equal(new[] { 2, 3 }, await Ids(new OrderListFilter(TableType: RestaurantTableType.Kabinet)));
        Assert.Equal(new[] { 1 }, await Ids(new OrderListFilter(RestaurantId: 1)));
        Assert.Equal(new[] { 1 }, await Ids(new OrderListFilter(ExcludeFinished: true)));
    }

    [Fact]
    public async Task A_period_keeps_the_orders_paid_inside_it_by_the_business_day()
    {
        AddOrder(1, 1, OrderStatus.Paid, paid: true, paidAt: NoonUtc);
        AddOrder(2, 1, OrderStatus.Paid, paid: true, paidAt: NoonUtc.AddDays(1));
        AddOrder(3);                                                              // never paid

        var inDay = await All().Handle(new GetAllOrdersQuery(new OrderListFilter(Period: ReportPeriod.Custom, From: Day, To: Day)), default);
        var lateOnly = await All().Handle(new GetAllOrdersQuery(new OrderListFilter(From: Day, To: Day, FromTime: TimeSpan.FromHours(13))), default);
        var oneDate = await All().Handle(new GetAllOrdersQuery(new OrderListFilter(From: Day.AddDays(1))), default);

        Assert.Equal(new[] { 1 }, inDay.Select(x => x.Id).ToArray());
        Assert.Empty(lateOnly);                                                   // paid at noon, the window starts at 13:00
        Assert.Equal(new[] { 2 }, oneDate.Select(x => x.Id).ToArray());           // one date alone is that one day
    }

    [Fact]
    public async Task The_opened_range_is_inclusive_at_both_ends()
    {
        AddOrder(1, opened: NoonUtc.AddHours(-1));
        AddOrder(2, opened: NoonUtc);
        AddOrder(3, opened: NoonUtc.AddHours(1));

        var r = await All().Handle(new GetAllOrdersQuery(new OrderListFilter(OpenedFromUtc: NoonUtc, OpenedToUtc: NoonUtc.AddHours(1))), default);

        Assert.Equal(new[] { 2, 3 }, r.Select(x => x.Id).OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task Listing_the_orders_mends_a_stale_line_total_and_an_unpaid_order_total_in_the_database()
    {
        AddOrder(1, total: 1m, lines: new[] { L(1, 3, 10m), L(2, 1, 2m, OrderLineStatus.Cancelled) }, discount: 5m);

        var r = Assert.Single(await All().Handle(new GetAllOrdersQuery(), default));

        Assert.Equal(25m, r.TotalAmount);                                         // 30 − 5; the cancelled line does not count
        Assert.Equal(25m, _db.Orders.AsNoTracking().Single().TotalAmount);
    }

    [Fact]
    public async Task A_paid_orders_total_is_never_rewritten_by_the_list()
    {
        AddOrder(1, 1, OrderStatus.Paid, paid: true, total: 99m, paidAt: NoonUtc, lines: new[] { L(1, 1, 10m) });

        Assert.Equal(99m, Assert.Single(await All().Handle(new GetAllOrdersQuery(), default)).TotalAmount);
    }

    // ---- one order ----

    private GetOrderByIdQueryHandler One() => new(Orders(), new EmployeeRepository(_db), _user);

    [Fact]
    public async Task One_order_comes_back_with_its_details_and_priced_lines()
    {
        AddOrder(1, lines: new[] { L(1, 2, 10m) }, total: 20m);

        var r = await One().Handle(new GetOrderByIdQuery(1), default);

        Assert.Equal(("O-1", "Mərkəz", "Masa 1", "Aygün Əliyeva"), (r.OrderNumber, r.RestaurantName, r.TableName, r.WaiterName));
        var line = Assert.Single(r.Lines);
        Assert.Equal(("Plov", 2, 10m, 20m), (line.MenuItemName, line.Quantity, line.UnitPrice, line.LineTotal));
        Assert.False(line.IsGift);
    }

    [Fact]
    public async Task An_order_of_another_company_or_a_missing_one_is_not_found()
    {
        AddOrder(1, company: 2);

        await Assert.ThrowsAnyAsync<Exception>(() => One().Handle(new GetOrderByIdQuery(1), default));
        await Assert.ThrowsAnyAsync<Exception>(() => One().Handle(new GetOrderByIdQuery(99), default));
    }

    [Fact]
    public async Task A_waiter_without_the_redirect_permission_sees_only_their_own_orders()
    {
        _user.HasPermission(AppPermissions.PosRedirectUser).Returns(false);
        AddOrder(1, waiter: 1);                                                   // theirs: employee 1 is user 7
        AddOrder(2, waiter: 2);

        Assert.Equal(1, (await One().Handle(new GetOrderByIdQuery(1), default)).Id);
        await Assert.ThrowsAnyAsync<Exception>(() => One().Handle(new GetOrderByIdQuery(2), default));
    }

    [Fact]
    public async Task A_user_who_is_no_employee_cannot_open_an_order_without_the_redirect_permission()
    {
        _user.HasPermission(AppPermissions.PosRedirectUser).Returns(false);
        _user.UserId.Returns(99);
        AddOrder(1);

        await Assert.ThrowsAnyAsync<Exception>(() => One().Handle(new GetOrderByIdQuery(1), default));
    }

    [Fact]
    public async Task Opening_an_order_mends_a_stale_total_in_the_database()
    {
        AddOrder(1, total: 1m, lines: new[] { L(1, 2, 10m) });

        var r = await One().Handle(new GetOrderByIdQuery(1), default);

        Assert.Equal(20m, r.TotalAmount);
        Assert.Equal(20m, _db.Orders.AsNoTracking().Single().TotalAmount);
    }

    // ---- cards ----

    [Fact]
    public async Task The_order_cards_count_todays_orders_the_open_ones_and_todays_paid_turnover_without_cancelled_orders()
    {
        var now = DateTime.UtcNow;
        AddOrder(1, opened: now);                                                                  // open, today
        AddOrder(2, 1, OrderStatus.Paid, paid: true, total: 30m, opened: now, paidAt: now);           // paid today
        AddOrder(3, 1, OrderStatus.Paid, paid: true, total: 12m, opened: now.AddDays(-9), paidAt: now.AddDays(-9));
        AddOrder(4, 1, OrderStatus.Cancelled, opened: now);
        AddOrder(5, 2, opened: now, company: 2);

        var c = await new GetOrderCardsQueryHandler(Orders(), Settings(), _user).Handle(new GetOrderCardsQuery(null), default);

        Assert.Equal((2, 1, 1, 30m), (c.TodayCount, c.OpenCount, c.PaidToday, c.TurnoverToday));
    }

    [Fact]
    public async Task The_order_cards_can_be_limited_to_one_branch()
    {
        var now = DateTime.UtcNow;
        AddOrder(1, 1, opened: now);
        AddOrder(2, 2, opened: now);

        var c = await new GetOrderCardsQueryHandler(Orders(), Settings(), _user).Handle(new GetOrderCardsQuery(2), default);

        Assert.Equal(1, c.TodayCount);
    }

    // ---- receipts of a period ----

    private GetReceiptsQueryHandler Receipts() => new(Orders(), Settings(), _user);

    [Fact]
    public async Task The_receipts_list_has_the_orders_paid_in_the_day_newest_first_with_a_count_and_a_total()
    {
        AddOrder(1, 1, OrderStatus.Paid, paid: true, total: 10m, paidAt: NoonUtc, method: PaymentMethod.Cash, receipt: "R-1");
        AddOrder(2, 2, OrderStatus.Paid, paid: true, total: 25m, paidAt: NoonUtc.AddHours(2), method: PaymentMethod.Card);
        AddOrder(3, 1, OrderStatus.Paid, paid: true, total: 5m, paidAt: NoonUtc.AddDays(2));
        AddOrder(4);

        var r = await Receipts().Handle(new GetReceiptsQuery(null, Day, Day, null), default);

        Assert.Equal((2, 35m), (r.Count, r.Total));
        Assert.Equal(new[] { 2, 1 }, r.Items.Select(x => x.Id).ToArray());
        var first = r.Items[1];
        Assert.Equal(("R-1", "Mərkəz", "Masa 1", "Aygün Əliyeva", "Cash"), (first.ReceiptNumber, first.RestaurantName, first.TableName, first.WaiterName, first.PaymentMethod));
        Assert.Equal((Day, Day), (r.FromDate, r.ToDate));
    }

    [Fact]
    public async Task The_receipts_list_can_be_limited_to_a_branch_and_to_a_time_range()
    {
        AddOrder(1, 1, OrderStatus.Paid, paid: true, total: 10m, paidAt: NoonUtc);
        AddOrder(2, 2, OrderStatus.Paid, paid: true, total: 25m, paidAt: NoonUtc.AddHours(3));

        Assert.Equal(1, (await Receipts().Handle(new GetReceiptsQuery(null, Day, Day, 2), default)).Count);
        var evening = await Receipts().Handle(new GetReceiptsQuery(null, Day, Day, null, TimeSpan.FromHours(14), TimeSpan.FromHours(23)), default);
        Assert.Equal(new[] { 2 }, evening.Items.Select(x => x.Id).ToArray());
    }

    [Fact]
    public async Task With_no_period_and_no_date_the_receipts_are_those_of_today()
    {
        var now = DateTime.UtcNow;
        AddOrder(1, 1, OrderStatus.Paid, paid: true, total: 10m, paidAt: now);
        AddOrder(2, 1, OrderStatus.Paid, paid: true, total: 25m, paidAt: now.AddDays(-5));

        var r = await Receipts().Handle(new GetReceiptsQuery(null, null, null, null), default);

        Assert.Equal(new[] { 1 }, r.Items.Select(x => x.Id).ToArray());
    }

    // ---- the payments of an order ----

    private GetOrderPaymentsQueryHandler Payments() => new(Orders(), new OrderPaymentRepository(_db), _user);

    private void Pay(int id, int orderId, PaymentMethod method, decimal amount, decimal service, int? lineId = null, int qty = 0, int? bank = null, DateTime? at = null)
    {
        var p = new OrderPayment { Id = id, CompanyId = 1, OrderId = orderId, Method = method, Amount = amount, ServiceChargeAmount = service, ReceivedAmount = amount + service, BankCounterpartyId = bank, PaidAtUtc = at ?? NoonUtc };
        if (lineId is { } l)
            p.Lines.Add(new OrderPaymentLine { OrderLineId = l, Quantity = qty, Amount = amount });
        _db.OrderPayments.Add(p);
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
    }

    [Fact]
    public async Task The_payments_of_an_order_show_what_is_paid_what_remains_and_how_much_of_each_line_is_settled()
    {
        var o = AddOrder(1, lines: new[] { L(1, 4, 10m) }, total: 40m);        // 40.00
        var lineId = 1000;
        Pay(1, 1, PaymentMethod.Cash, 10m, 1m, lineId, 1);

        var r = await Payments().Handle(new GetOrderPaymentsQuery(1), default);

        Assert.Equal((10m, 30m, 1m), (r.PaidAmount, r.RemainingAmount, r.DiscountFactor));
        var paidLine = Assert.Single(r.PaidLines);
        Assert.Equal((lineId, 1), (paidLine.OrderLineId, paidLine.PaidQuantity));
        var pay = Assert.Single(r.Payments);
        Assert.Equal(("Cash", 10m, 1m), (pay.Method, pay.Amount, pay.ServiceChargeAmount));
        Assert.Equal(("Plov", 1, 10m), (pay.Lines[0].MenuItemName, pay.Lines[0].Quantity, pay.Lines[0].Amount));
    }

    [Fact]
    public async Task The_payments_apply_the_order_discount_to_the_remaining_amount_and_a_paid_order_has_nothing_remaining()
    {
        AddOrder(1, lines: new[] { L(1, 4, 10m) }, discount: 10m);               // 40 − 10 = 30, factor 0.75
        AddOrder(2, 1, OrderStatus.Paid, paid: true, total: 20m, lines: new[] { L(1, 2, 10m) });

        var open = await Payments().Handle(new GetOrderPaymentsQuery(1), default);
        var paid = await Payments().Handle(new GetOrderPaymentsQuery(2), default);

        Assert.Equal((30m, 0.75m), (open.RemainingAmount, open.DiscountFactor));
        Assert.Equal(0m, paid.RemainingAmount);
    }

    [Fact]
    public async Task The_payments_of_an_order_of_another_company_are_not_found()
    {
        AddOrder(1, company: 2);

        await Assert.ThrowsAsync<NotFoundException>(() => Payments().Handle(new GetOrderPaymentsQuery(1), default));
    }

    // ---- the receipt print ----

    private GetOrderReceiptQueryHandler Receipt() => new(Orders(), Settings(), _user, new OrderPaymentRepository(_db));

    [Fact]
    public async Task The_receipt_of_an_unpaid_order_groups_like_lines_and_adds_up_the_bill()
    {
        AddOrder(1, discount: 2m, lines: new[] { L(1, 1, 10m), L(1, 2, 10m), L(2, 1, 2m, OrderLineStatus.Cancelled) });

        var r = await Receipt().Handle(new GetOrderReceiptQuery(1), default);

        var plov = Assert.Single(r.Lines);
        Assert.Equal(("Plov", 3, 30m), (plov.MenuItemName, plov.Quantity, plov.LineTotal));
        Assert.Equal((30m, 28m, "RCPT-1", "Mərkəz", "Masa 1"), (r.TotalAmount, r.GrandTotal, r.ReceiptNumber, r.RestaurantName, r.TableName));
        Assert.False(r.IsFiscal);
    }

    [Fact]
    public async Task The_receipt_lists_each_line_when_the_company_does_not_group_quantities()
    {
        var s = _db.CompanySettings.Single();
        s.PrintGroupQuantities = false;
        _db.SaveChanges();
        AddOrder(1, lines: new[] { L(1, 1, 10m), L(1, 2, 10m) });

        Assert.Equal(2, (await Receipt().Handle(new GetOrderReceiptQuery(1), default)).Lines.Count);
    }

    [Fact]
    public async Task A_gifted_line_is_marked_on_the_receipt_and_costs_nothing()
    {
        AddOrder(1, lines: new[] { L(1, 1, 10m) });
        var line = _db.OrderLines.Single();
        line.IsGift = true;
        _db.SaveChanges();

        var r = await Receipt().Handle(new GetOrderReceiptQuery(1), default);

        var l = Assert.Single(r.Lines);
        Assert.Equal(("Plov (Hədiyyə)", 0m), (l.MenuItemName, l.LineTotal));
    }

    [Fact]
    public async Task A_fiscal_receipt_carries_the_vat_backed_out_of_the_prices_and_a_plain_one_does_not()
    {
        _db.CompanySettings.Single().DefaultVatPercent = 18m;
        _db.SaveChanges();
        AddOrder(1, lines: new[] { L(1, 1, 11.8m) });

        var fiscal = await Receipt().Handle(new GetOrderReceiptQuery(1, Fiscal: true), default);
        var plain = await Receipt().Handle(new GetOrderReceiptQuery(1), default);

        Assert.Equal((true, 18m, 1.8m), (fiscal.IsFiscal, fiscal.VatPercent, fiscal.VatAmount));
        Assert.Equal((false, null, 0m), (plain.IsFiscal, plain.VatPercent, plain.VatAmount));
    }

    [Fact]
    public async Task The_receipt_of_a_paid_order_splits_the_money_by_how_it_was_paid()
    {
        AddOrder(1, 1, OrderStatus.Paid, paid: true, total: 40m, paidAt: NoonUtc, method: PaymentMethod.Card, receipt: "R-9", lines: new[] { L(1, 4, 10m) });
        AddOrder(2, 1, OrderStatus.Paid, paid: true, total: 20m, paidAt: NoonUtc, method: PaymentMethod.Cash, lines: new[] { L(1, 2, 10m) });
        Pay(1, 2, PaymentMethod.Cash, 8m, 0m, 1004, 1);
        Pay(2, 2, PaymentMethod.Card, 12m, 1m, 1004, 1);

        var single = await Receipt().Handle(new GetOrderReceiptQuery(1), default);
        var mixed = await Receipt().Handle(new GetOrderReceiptQuery(2), default);

        Assert.Equal(("R-9", "Card", 0m, 40m), (single.ReceiptNumber, single.PaymentMethod, single.CashPaidAmount, single.CardPaidAmount));
        Assert.Equal(("Mixed", 8m, 13m), (mixed.PaymentMethod, mixed.CashPaidAmount, mixed.CardPaidAmount));
        Assert.Equal(20m, mixed.GrandTotal);
    }

    [Fact]
    public async Task The_receipt_names_the_bank_of_each_card_payment()
    {
        _db.Counterparties.AddRange(
            new Counterparty { Id = 71, CompanyId = 1, Name = "ABB", IsBank = true, CategoryId = 1 },
            new Counterparty { Id = 72, CompanyId = 1, Name = "Kapital Bank", IsBank = true, CategoryId = 1 });
        _db.SaveChanges();
        AddOrder(1, 1, OrderStatus.Paid, paid: true, total: 40m, paidAt: NoonUtc, method: PaymentMethod.Card, lines: new[] { L(1, 4, 10m) });
        _db.Orders.Single(o => o.Id == 1).BankCounterpartyId = 71;
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
        AddOrder(2, 1, OrderStatus.Paid, paid: true, total: 30m, paidAt: NoonUtc, lines: new[] { L(1, 3, 10m) });
        Pay(1, 2, PaymentMethod.Cash, 5m, 0m);
        Pay(2, 2, PaymentMethod.Card, 10m, 1m, bank: 71);
        Pay(3, 2, PaymentMethod.Card, 14m, 0m, bank: 72);

        var single = await Receipt().Handle(new GetOrderReceiptQuery(1), default);
        var mixed = await Receipt().Handle(new GetOrderReceiptQuery(2), default);
        _db.ChangeTracker.Clear();
        var share = await Receipt().Handle(new GetOrderReceiptQuery(2, PaymentId: 3), default);

        Assert.Equal(new OrderReceiptCardPayment[] { new("ABB", 40m) }, single.CardPayments);
        Assert.Equal(new OrderReceiptCardPayment[] { new("ABB", 11m), new("Kapital Bank", 14m) }, mixed.CardPayments);
        Assert.Equal(new OrderReceiptCardPayment[] { new("Kapital Bank", 14m) }, share.CardPayments);
    }

    [Fact]
    public async Task A_payments_own_receipt_has_its_share_with_the_earlier_guests_items_marked_paid_and_the_service_charge()
    {
        AddOrder(1, 1, OrderStatus.Paid, paid: true, total: 20m, paidAt: NoonUtc, lines: new[] { L(1, 2, 10m) });
        Pay(1, 1, PaymentMethod.Cash, 10m, 1m, 1000, 1);
        Pay(2, 1, PaymentMethod.Card, 10m, 2m, 1000, 1);

        var second = await Receipt().Handle(new GetOrderReceiptQuery(1, PaymentId: 2), default);

        Assert.Equal("RCPT-1-P2", second.ReceiptNumber);
        Assert.Equal(new[] { true, false }, second.Lines.Select(l => l.PaidEarlier).ToArray());
        Assert.Equal((10m, 2m, 12m, "Card"), (second.TotalAmount, second.ServiceChargeAmount, second.GrandTotal, second.PaymentMethod));
        Assert.Equal(12m, second.CardPaidAmount);
    }

    [Fact]
    public async Task A_payments_receipt_shows_the_same_dish_from_two_lines_as_one_row()
    {
        AddOrder(1, lines: new[] { L(1, 1, 10m), L(1, 1, 10m) });
        var ids = _db.OrderLines.Select(l => l.Id).OrderBy(id => id).ToList();
        var payment = new OrderPayment { Id = 1, CompanyId = 1, OrderId = 1, Method = PaymentMethod.Cash, Amount = 20m, PaidAtUtc = NoonUtc };
        foreach (var id in ids)
            payment.Lines.Add(new OrderPaymentLine { OrderLineId = id, Quantity = 1, Amount = 10m });
        _db.OrderPayments.Add(payment);
        _db.SaveChanges();
        _db.ChangeTracker.Clear();

        var row = Assert.Single((await Receipt().Handle(new GetOrderReceiptQuery(1, PaymentId: 1), default)).Lines);

        Assert.Equal(("Plov", 2, 20m), (row.MenuItemName, row.Quantity, row.LineTotal));
    }

    [Fact]
    public async Task A_payment_made_by_amount_shows_as_one_line_and_a_foreign_payment_or_order_is_not_found()
    {
        AddOrder(1, lines: new[] { L(1, 2, 10m) });
        AddOrder(2, lines: new[] { L(1, 1, 10m) });
        Pay(1, 1, PaymentMethod.Cash, 7m, 0m);

        var r = await Receipt().Handle(new GetOrderReceiptQuery(1, PaymentId: 1), default);
        Assert.Equal(("Hesabdan ödəniş", 7m), (r.Lines.Single().MenuItemName, r.Lines.Single().LineTotal));

        await Assert.ThrowsAsync<NotFoundException>(() => Receipt().Handle(new GetOrderReceiptQuery(2, PaymentId: 1), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Receipt().Handle(new GetOrderReceiptQuery(99), default));
    }

    // ---- sales documents ----

    private GetSalesDocumentsQueryHandler Documents() => new(new SalesDocumentRepository(_db), Settings(), _user);
    private ExportSalesDocumentsQueryHandler Export() => new(new SalesDocumentRepository(_db), Settings(), _user);

    private static SalesDocumentsRequest Req(Action<SalesDocumentsRequest>? set = null)
    {
        var r = new SalesDocumentsRequest { From = Day, To = Day };
        set?.Invoke(r);
        return r;
    }

    private void SeedDocuments()
    {
        AddOrder(1, 1, OrderStatus.Paid, paid: true, total: 90m, discount: 10m, paidAt: NoonUtc, method: PaymentMethod.Cash, receipt: "R-1");
        AddOrder(2, 2, OrderStatus.Paid, paid: true, total: 50m, paidAt: NoonUtc.AddHours(1), method: PaymentMethod.Card, receipt: "R-2");
        AddOrder(3, 1, OrderStatus.Cancelled, opened: NoonUtc);
        AddOrder(4);                                                              // open: not a document
        _db.SaleReturns.Add(new SaleReturn { CompanyId = 1, RestaurantId = 1, OrderId = 1, ReturnNumber = "RT-1", TotalAmount = 15m, PaymentMethod = PaymentMethod.Cash });
        _db.SaveChanges();
    }

    [Fact]
    public async Task The_sales_documents_are_the_paid_and_cancelled_orders_with_a_summary_and_each_ones_money_split()
    {
        SeedDocuments();

        var r = await Documents().Handle(new GetSalesDocumentsQuery(Req()), default);

        Assert.Equal((3, 3), (r.TotalCount, r.Items.Count));
        Assert.Equal((140m, 2, 10m, 1), (r.Summary.TotalSales, r.Summary.ReceiptCount, r.Summary.TotalDiscount, r.Summary.CancelledCount));
        var one = r.Items.Single(x => x.Id == 1);
        Assert.Equal(("R-1", 90m, 0m, 15m, 10m), (one.Number, one.CashAmount, one.CardAmount, one.ReturnedAmount, one.DiscountPercent));
        Assert.Equal("Paid", one.Status);
        Assert.Equal("Cancelled", r.Items.Single(x => x.Id == 3).Status);
        Assert.Equal(("O-3", "Aygün Əliyeva"), (r.Items.Single(x => x.Id == 3).Number, r.Items.Single(x => x.Id == 3).WaiterName));
    }

    [Fact]
    public async Task The_sales_documents_filter_by_status_branch_and_a_case_insensitive_search()
    {
        SeedDocuments();

        Assert.Equal(new[] { 3 }, (await Documents().Handle(new GetSalesDocumentsQuery(Req(r => r.Status = "cancelled")), default)).Items.Select(x => x.Id).ToArray());
        Assert.Equal(2, (await Documents().Handle(new GetSalesDocumentsQuery(Req(r => r.Status = "PAID")), default)).TotalCount);
        Assert.Equal(new[] { 2 }, (await Documents().Handle(new GetSalesDocumentsQuery(Req(r => r.RestaurantId = 2)), default)).Items.Where(x => x.Status == "Paid").Select(x => x.Id).ToArray());
        Assert.Equal(new[] { 2 }, (await Documents().Handle(new GetSalesDocumentsQuery(Req(r => r.Search = " r-2 ")), default)).Items.Select(x => x.Id).ToArray());
        Assert.Equal(new[] { 1 }, (await Documents().Handle(new GetSalesDocumentsQuery(Req(r => r.Search = "MASA 1")), default)).Items.Where(x => x.Id == 1).Select(x => x.Id).ToArray());
    }

    [Fact]
    public async Task The_sales_documents_are_paged_newest_first_and_the_page_size_is_kept_within_bounds()
    {
        SeedDocuments();

        var first = await Documents().Handle(new GetSalesDocumentsQuery(Req(r => { r.PageSize = 2; r.Page = 1; })), default);
        var second = await Documents().Handle(new GetSalesDocumentsQuery(Req(r => { r.PageSize = 2; r.Page = 2; })), default);
        var clamped = await Documents().Handle(new GetSalesDocumentsQuery(Req(r => { r.PageSize = 0; r.Page = -3; })), default);

        Assert.Equal(new[] { 2, 3 }.Length, first.Items.Count);
        Assert.Single(second.Items);
        Assert.Equal(3, first.TotalCount);
        Assert.Equal((1, 1), (clamped.Page, clamped.PageSize));
        Assert.Equal(2, first.Items[0].Id);                                       // paid an hour after the first
    }

    [Fact]
    public async Task The_sales_summary_compares_with_the_period_before_it()
    {
        SeedDocuments();
        AddOrder(5, 1, OrderStatus.Paid, paid: true, total: 70m, paidAt: NoonUtc.AddDays(-1), method: PaymentMethod.Cash);

        var r = await Documents().Handle(new GetSalesDocumentsQuery(Req()), default);

        Assert.Equal(100m, Math.Round(r.Summary.SalesChangePercent ?? 0m, 0));    // 140 against 70
    }

    [Fact]
    public async Task The_export_is_a_utf8_csv_with_a_header_a_row_per_document_and_formulas_defused()
    {
        SeedDocuments();
        var o = _db.Orders.Single(x => x.Id == 1);
        o.ReceiptNumber = "=HYPERLINK(1)";
        _db.SaveChanges();

        var bytes = await Export().Handle(new ExportSalesDocumentsQuery(Req()), default);

        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray());
        var lines = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(4, lines.Length);                                            // header and three documents
        Assert.StartsWith("Çap nömrəsi;Tarix;Saat", lines[0]);
        Assert.Contains(lines, l => l.StartsWith("'=HYPERLINK(1);2026-11-15;12:00;Mərkəz;Masa 1;Aygün Əliyeva;90.00;10.00;"));
        Assert.Contains(lines, l => l.EndsWith("Ləğv edilib"));
        Assert.Contains(lines, l => l.EndsWith("Ödənilib"));
    }
}
