using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Interfaces.Abstracts.İnterfaces;
using Application.Common.Models;
using Application.Orders.Commands.Bill;
using Application.Orders.Commands.ChangeReceiptPayment;
using Application.Orders.Commands.EditReceiptLine;
using Application.Orders.Commands.EmailReceipt;
using Application.Orders.Commands.PrintKitchenTicket;
using Application.Orders.Commands.Update;
using Application.Orders.Dtos;
using Application.Order.Dtos.Request;
using Application.Orders.Queries.GetReceipt;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Application.Orders.Dtos.Request;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Persistence.Repositories;
using Xunit;

namespace Tests;

/// <summary>Corrections of a paid receipt, the "march" order to the kitchen, the receipt e-mail, the kitchen ticket and the order update.</summary>
public class OrderReceiptEditMarsEmailKitchenTicketTests
{
    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly INetworkPrinterService _network = Substitute.For<INetworkPrinterService>();

    public OrderReceiptEditMarsEmailKitchenTicketTests()
    {
        _user.CompanyId.Returns(1);
        _user.UserId.Returns(7);
        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = 1, Name = "Mərkəz" });
        _db.Restaurants.Add(new Restaurant { Id = 2, CompanyId = 1, Name = "Sahil" });
        _db.RestaurantTables.Add(new RestaurantTable { Id = 1, CompanyId = 1, RestaurantId = 1, Name = "Masa 1", Capacity = 4 });
        _db.RestaurantTables.Add(new RestaurantTable { Id = 2, CompanyId = 1, RestaurantId = 2, Name = "Masa 2", Capacity = 4 });
        _db.Departments.Add(new Department { Id = 1, CompanyId = 1, Name = "Zal" });
        _db.Positions.Add(new Position { Id = 1, CompanyId = 1, Name = "Ofisiant" });
        _db.Employees.Add(new Employee { Id = 1, CompanyId = 1, FirstName = "Aygün", LastName = "Əliyeva", DepartmentId = 1, PositionId = 1, RestaurantId = 1, UserId = 70 });
        _db.Employees.Add(new Employee { Id = 2, CompanyId = 1, FirstName = "Rəşad", LastName = "Quliyev", DepartmentId = 1, PositionId = 1, RestaurantId = 1, UserId = 71 });
        _db.PrinterStationTypes.Add(new PrinterStationType { Id = 1, CompanyId = 1, Name = "Stansiya" });
        _db.Printers.Add(new Printer { Id = 1, CompanyId = 1, RestaurantId = 1, Name = "Mətbəx", StationTypeId = 1, IpAddress = "10.0.0.1", Port = 9100, IsActive = true });
        _db.Printers.Add(new Printer { Id = 2, CompanyId = 1, RestaurantId = 1, Name = "Bar", StationTypeId = 1, IpAddress = "10.0.0.2", Port = 9100, IsActive = true });
        _db.Printers.Add(new Printer { Id = 3, CompanyId = 1, RestaurantId = 1, Name = "Şef", StationTypeId = 1, IpAddress = "10.0.0.3", Port = 9100, IsActive = true, IsChiefPrinter = true });
        _db.MenuItems.Add(new MenuItem { Id = 1, CompanyId = 1, Name = "Plov", Price = 10m, PrinterId = 1 });
        _db.MenuItems.Add(new MenuItem { Id = 2, CompanyId = 1, Name = "Çay", Price = 2m, PrinterId = 2 });
        _db.MenuItems.Add(new MenuItem { Id = 3, CompanyId = 1, Name = "Set menyu", Price = 30m, PrinterId = 1, IsSet = true });
        _db.MenuItems.Add(new MenuItem { Id = 4, CompanyId = 1, Name = "Vaxtlı", Price = 12m, PrinterId = 1, IsTimeBased = true });
        _db.SaveChanges();
    }

    private Order AddOrder(int id = 1, OrderStatus status = OrderStatus.Open, Action<Order>? tweak = null,
        params (int Id, int Item, int Qty, decimal Price, OrderLineStatus Status)[] lines)
    {
        var o = new Order { Id = id, CompanyId = 1, OrderNumber = $"O-{id}", Status = status, RestaurantId = 1, TableId = 1, WaiterId = 1, OpenedAt = DateTime.UtcNow };
        foreach (var l in lines)
            o.Lines.Add(new OrderLine { Id = l.Id, CompanyId = 1, MenuItemId = l.Item, Quantity = l.Qty, UnitPrice = l.Price, LineTotal = l.Qty * l.Price, Status = l.Status });
        tweak?.Invoke(o);
        _db.Orders.Add(o);
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
        return o;
    }

    private Order Fresh(int id = 1) => _db.Orders.AsNoTracking().Include(o => o.Lines).Single(o => o.Id == id);

    private Order AddPaid(int id = 1, PaymentMethod method = PaymentMethod.Cash, decimal total = 30m, decimal received = 50m, int qty = 3, Action<Order>? tweak = null)
        => AddOrder(id, OrderStatus.Paid, o =>
        {
            o.IsPaid = true; o.PaymentMethod = method; o.TotalAmount = total; o.PaidAmount = received; o.ChangeAmount = received - total;
            o.ReceiptNumber = $"R-{id}"; o.PaidAt = DateTime.UtcNow;
            tweak?.Invoke(o);
        }, (100 + id, 1, qty, 10m, OrderLineStatus.Served));

    private void AddPayment(int id, int orderId, PaymentMethod method, decimal amount, decimal received, int? lineId = null, int qty = 0)
    {
        var p = new OrderPayment { Id = id, CompanyId = 1, OrderId = orderId, Method = method, Amount = amount, ReceivedAmount = received, ChangeAmount = received - amount };
        if (lineId is { } l)
            p.Lines.Add(new OrderPaymentLine { OrderLineId = l, Quantity = qty, Amount = amount });
        _db.OrderPayments.Add(p);
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
    }

    // ---- change the payment method of a receipt ----

    private readonly ICounterpartyRepository _counterparties = Substitute.For<ICounterpartyRepository>();

    private ChangeReceiptPaymentCommandHandler ChangePayment() =>
        new(new OrderRepository(_db), new OrderPaymentRepository(_db), _counterparties, _user, _audit);

    private static ChangeReceiptPaymentCommand Change(int orderId, string method, int? bank = null, int? paymentId = null, string reason = "səhv seçilib")
        => new(orderId, new ChangeReceiptPaymentRequest { Method = method, BankId = bank, PaymentId = paymentId, Reason = reason });

    private void Bank(int id, bool isBank = true, bool active = true) =>
        _counterparties.GetByIdAsync(id, 1, Arg.Any<CancellationToken>()).Returns(new Counterparty { Id = id, CompanyId = 1, Name = "ABB", IsBank = isBank, IsActive = active });

    [Fact]
    public async Task A_cash_receipt_changed_to_card_takes_the_bank_pays_exactly_the_total_and_is_audited()
    {
        AddPaid();
        Bank(9);

        var r = await ChangePayment().Handle(Change(1, "card", bank: 9), default);

        var o = Fresh();
        Assert.Equal((PaymentMethod.Card, 9, 30m, 0m), (o.PaymentMethod, o.BankCounterpartyId, o.PaidAmount, o.ChangeAmount));
        Assert.Equal(("Card", 30m), (r.PaymentMethod, r.PaidAmount));
        await _audit.Received(1).LogAsync(Arg.Is<AuditLogEntry>(e => e.ActionType == "ReceiptPaymentChanged" && e.EntityId == "1" && e.Message!.Contains("səhv seçilib")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_card_receipt_changed_to_cash_drops_the_bank_and_keeps_what_covers_the_total()
    {
        AddPaid(method: PaymentMethod.Card, received: 30m, tweak: o => o.BankCounterpartyId = 9);

        await ChangePayment().Handle(Change(1, "Cash"), default);

        var o = Fresh();
        Assert.Equal((PaymentMethod.Cash, null, 30m, 0m), (o.PaymentMethod, o.BankCounterpartyId, o.PaidAmount, o.ChangeAmount));
    }

    [Fact]
    public async Task A_single_payment_row_changes_with_the_receipt_and_a_split_receipt_needs_the_payment_named()
    {
        AddPaid(1, qty: 3);
        AddPayment(1, 1, PaymentMethod.Cash, 30m, 50m, 101, 3);
        AddPaid(2, qty: 3);
        AddPayment(2, 2, PaymentMethod.Cash, 10m, 10m, 102, 1);
        AddPayment(3, 2, PaymentMethod.Cash, 20m, 20m, 102, 2);
        Bank(9);

        await ChangePayment().Handle(Change(1, "Card", bank: 9), default);
        var single = _db.OrderPayments.AsNoTracking().Single(p => p.Id == 1);
        Assert.Equal((PaymentMethod.Card, 9, 30m), (single.Method, single.BankCounterpartyId, single.ReceivedAmount));

        await Assert.ThrowsAsync<BadRequestException>(() => ChangePayment().Handle(Change(2, "Card", bank: 9), default));       // which one?
        await ChangePayment().Handle(Change(2, "Card", bank: 9, paymentId: 3), default);
        var methods = _db.OrderPayments.AsNoTracking().Where(p => p.OrderId == 2).OrderBy(p => p.Id).Select(p => p.Method).ToList();
        Assert.Equal(new[] { PaymentMethod.Cash, PaymentMethod.Card }, methods);
        Assert.Equal(PaymentMethod.Cash, Fresh(2).PaymentMethod);                    // the receipt keeps its own method while split
        await Assert.ThrowsAsync<BadRequestException>(() => ChangePayment().Handle(Change(2, "Card", bank: 9, paymentId: 99), default));
    }

    [Fact]
    public async Task A_credit_receipt_or_payment_cannot_change_and_only_cash_or_card_can_be_chosen()
    {
        AddPaid(1, PaymentMethod.Credit);
        AddPaid(2);
        AddPayment(1, 2, PaymentMethod.Credit, 30m, 0m, 102, 3);
        Bank(9);

        await Assert.ThrowsAsync<BadRequestException>(() => ChangePayment().Handle(Change(1, "Cash"), default));
        await Assert.ThrowsAsync<BadRequestException>(() => ChangePayment().Handle(Change(2, "Cash"), default));
        await Assert.ThrowsAsync<BadRequestException>(() => ChangePayment().Handle(Change(2, "Credit"), default));
        await Assert.ThrowsAsync<BadRequestException>(() => ChangePayment().Handle(Change(2, "bitcoin"), default));
    }

    [Fact]
    public async Task A_card_payment_needs_a_real_active_bank()
    {
        AddPaid();
        Bank(8, isBank: false);
        Bank(7, active: false);

        await Assert.ThrowsAsync<BadRequestException>(() => ChangePayment().Handle(Change(1, "Card"), default));
        await Assert.ThrowsAsync<BadRequestException>(() => ChangePayment().Handle(Change(1, "Card", bank: 8), default));
        await Assert.ThrowsAsync<BadRequestException>(() => ChangePayment().Handle(Change(1, "Card", bank: 7), default));
        await Assert.ThrowsAsync<BadRequestException>(() => ChangePayment().Handle(Change(1, "Card", bank: 55), default));
        Assert.Equal(PaymentMethod.Cash, Fresh().PaymentMethod);
    }

    [Fact]
    public async Task A_receipt_edit_needs_a_reason_a_paid_receipt_and_the_users_own_company()
    {
        AddOrder(1);
        AddPaid(2);
        _db.Orders.Add(new Order { Id = 3, CompanyId = 2, OrderNumber = "O-3", Status = OrderStatus.Paid, IsPaid = true, RestaurantId = 1, TableId = 1, WaiterId = 1, OpenedAt = DateTime.UtcNow });
        _db.SaveChanges();
        Bank(9);

        await Assert.ThrowsAsync<BadRequestException>(() => ChangePayment().Handle(Change(2, "Card", bank: 9, reason: "  "), default));
        await Assert.ThrowsAsync<BadRequestException>(() => ChangePayment().Handle(Change(1, "Card", bank: 9), default));      // not paid yet
        await Assert.ThrowsAsync<NotFoundException>(() => ChangePayment().Handle(Change(3, "Card", bank: 9), default));
        await Assert.ThrowsAsync<NotFoundException>(() => ChangePayment().Handle(Change(99, "Card", bank: 9), default));
    }

    // ---- change the quantity of a receipt line ----

    private readonly IRecipeStockDeductionService _stock = Substitute.For<IRecipeStockDeductionService>();

    private EditReceiptLineCommandHandler EditLine() => new(new OrderRepository(_db), new OrderPaymentRepository(_db), _stock, _user, _audit);

    private static EditReceiptLineCommand Edit(int orderId, int lineId, int qty, string reason = "səhv sayılıb")
        => new(orderId, lineId, new EditReceiptLineRequest { Quantity = qty, Reason = reason });

    [Fact]
    public async Task A_lines_quantity_is_corrected_and_the_total_the_single_payment_and_the_change_follow()
    {
        AddPaid(qty: 3);                                                  // 30.00 paid with 50.00
        AddPayment(1, 1, PaymentMethod.Cash, 30m, 50m, 101, 3);

        var r = await EditLine().Handle(Edit(1, 101, 2), default);

        Assert.Equal((20m, 50m, 30m), (r.TotalAmount, r.PaidAmount, r.ChangeAmount));
        var payment = _db.OrderPayments.AsNoTracking().Include(p => p.Lines).Single();
        Assert.Equal((20m, 50m, 30m), (payment.Amount, payment.ReceivedAmount, payment.ChangeAmount));
        Assert.Equal((2, 20m), (payment.Lines.Single().Quantity, payment.Lines.Single().Amount));
        await _audit.Received(1).LogAsync(Arg.Is<AuditLogEntry>(e => e.ActionType == "ReceiptItemsChanged" && e.Message!.Contains("3 → 2")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_discount_is_capped_to_what_is_left_and_a_card_payment_pays_exactly_the_new_total()
    {
        AddPaid(1, PaymentMethod.Card, total: 25m, received: 25m, qty: 3, tweak: o => o.DiscountAmount = 5m);

        var r = await EditLine().Handle(Edit(1, 101, 1), default);

        Assert.Equal(5m, r.TotalAmount);                                  // 10 − 5
        Assert.Equal((5m, 0m), (r.PaidAmount, r.ChangeAmount));
    }

    [Fact]
    public async Task Taking_a_line_to_zero_cancels_it_but_the_last_line_must_stay()
    {
        AddOrder(1, OrderStatus.Paid, o => { o.IsPaid = true; o.PaymentMethod = PaymentMethod.Cash; o.TotalAmount = 22m; o.PaidAmount = 22m; o.ReceiptNumber = "R-1"; },
            (101, 1, 2, 10m, OrderLineStatus.Served), (102, 2, 1, 2m, OrderLineStatus.Served));

        await EditLine().Handle(Edit(1, 102, 0), default);

        Assert.Equal(OrderLineStatus.Cancelled, Fresh().Lines.Single(l => l.Id == 102).Status);
        Assert.Equal(20m, Fresh().TotalAmount);
        await Assert.ThrowsAsync<BadRequestException>(() => EditLine().Handle(Edit(1, 101, 0), default));
    }

    [Fact]
    public async Task The_stock_is_given_back_and_taken_again_for_a_deducted_line_but_not_for_a_line_that_was_never_deducted()
    {
        AddPaid(1, qty: 3);
        _db.OrderLines.Single(l => l.Id == 101).IsStockDeducted = true;
        _db.SaveChanges();
        _db.ChangeTracker.Clear();

        await EditLine().Handle(Edit(1, 101, 2), default);
        await _stock.Received(1).RestoreForOrderLineAsync(Arg.Is<OrderLine>(l => l.Id == 101), Arg.Any<CancellationToken>());
        await _stock.Received(1).DeductForOrderLineAsync(Arg.Is<OrderLine>(l => l.Id == 101), Arg.Any<CancellationToken>());

        _stock.ClearReceivedCalls();
        AddPaid(2, qty: 3);
        await EditLine().Handle(Edit(2, 102, 2), default);
        await _stock.DidNotReceiveWithAnyArgs().RestoreForOrderLineAsync(default!, default);
        await _stock.DidNotReceiveWithAnyArgs().DeductForOrderLineAsync(default!, default);
    }

    [Fact]
    public async Task A_line_edit_is_refused_for_a_fiscal_receipt_a_missing_line_an_unchanged_or_negative_quantity_and_set_or_timed_items()
    {
        AddPaid(1, tweak: o => o.IsFiscal = true);
        AddPaid(2);
        AddOrder(3, OrderStatus.Paid, o => { o.IsPaid = true; o.PaymentMethod = PaymentMethod.Cash; o.ReceiptNumber = "R-3"; },
            (301, 3, 1, 30m, OrderLineStatus.Served), (302, 4, 1, 12m, OrderLineStatus.Served), (303, 1, 1, 10m, OrderLineStatus.Served));

        await Assert.ThrowsAsync<BadRequestException>(() => EditLine().Handle(Edit(1, 101, 1), default));
        await Assert.ThrowsAsync<NotFoundException>(() => EditLine().Handle(Edit(2, 999, 1), default));
        await Assert.ThrowsAsync<BadRequestException>(() => EditLine().Handle(Edit(2, 102, 3), default));      // same as now
        await Assert.ThrowsAsync<BadRequestException>(() => EditLine().Handle(Edit(2, 102, -1), default));
        await Assert.ThrowsAsync<BadRequestException>(() => EditLine().Handle(Edit(3, 301, 2), default));      // a set
        await Assert.ThrowsAsync<BadRequestException>(() => EditLine().Handle(Edit(3, 302, 2), default));      // time based
    }

    [Fact]
    public async Task A_receipt_paid_in_parts_or_on_credit_keeps_its_lines()
    {
        AddPaid(1);
        AddPayment(1, 1, PaymentMethod.Cash, 10m, 10m, 101, 1);
        AddPayment(2, 1, PaymentMethod.Cash, 20m, 20m, 101, 2);
        AddPaid(2, PaymentMethod.Credit);
        AddPaid(3);
        AddPayment(3, 3, PaymentMethod.Credit, 30m, 0m, 103, 3);

        await Assert.ThrowsAsync<BadRequestException>(() => EditLine().Handle(Edit(1, 101, 2), default));
        await Assert.ThrowsAsync<BadRequestException>(() => EditLine().Handle(Edit(2, 102, 2), default));
        await Assert.ThrowsAsync<BadRequestException>(() => EditLine().Handle(Edit(3, 103, 2), default));
        Assert.Equal(3, Fresh(1).Lines.Single().Quantity);
    }

    // ---- "marş" ----

    private SendMarsCommandHandler Mars() => new(new OrderRepository(_db), new PrinterRepository(_db), _network, new CompanySettingsRepository(_db), _user);

    private void MarsOn(Action<CompanySettings>? tweak = null)
    {
        var s = new CompanySettings { CompanyId = 1, PosMarsEnabled = true };
        tweak?.Invoke(s);
        _db.CompanySettings.Add(s);
        _db.SaveChanges();
    }

    [Fact]
    public async Task March_releases_every_hold_and_prints_one_ticket_per_printer_of_what_the_kitchen_has_and_has_not_finished()
    {
        MarsOn();
        var sent = DateTime.UtcNow.AddMinutes(-3);
        AddOrder(tweak: o => { o.HoldUntilUtc = DateTime.UtcNow.AddMinutes(20); o.Lines.First().HoldUntilUtc = DateTime.UtcNow.AddMinutes(20); },
            lines: new[] { (10, 1, 2, 10m, OrderLineStatus.Pending), (11, 2, 1, 2m, OrderLineStatus.InPreparation), (12, 1, 1, 10m, OrderLineStatus.Ready), (13, 1, 1, 10m, OrderLineStatus.Pending) });
        foreach (var l in _db.OrderLines.Where(l => l.Id != 13)) l.KitchenPrintedAt = sent;                 // line 13 never reached the kitchen
        _db.SaveChanges();
        _db.ChangeTracker.Clear();

        var printed = await Mars().Handle(new SendMarsCommand(1), default);

        Assert.Equal(2, printed);                                                                            // kitchen and bar
        var o = Fresh();
        Assert.Null(o.HoldUntilUtc);
        Assert.All(o.Lines, l => Assert.Null(l.HoldUntilUtc));
        await _network.Received(1).PrintAsync("10.0.0.1", 9100, Arg.Is<string>(c => c.Contains("*** MARŞ ***") && c.Contains("2 x Plov") && !c.Contains("1 x Plov") && c.Contains("Masa 1") && c.Contains("Mərkəz")), Arg.Any<CancellationToken>(), Arg.Any<PrinterLanguage>());
        await _network.Received(1).PrintAsync("10.0.0.2", 9100, Arg.Is<string>(c => c.Contains("1 x Çay")), Arg.Any<CancellationToken>(), Arg.Any<PrinterLanguage>());
    }

    [Fact]
    public async Task March_skips_a_switched_off_printer_and_leaves_out_the_business_name_when_the_company_does()
    {
        MarsOn(s => s.PrintKitchenShowBusinessName = false);
        _db.Printers.Single(p => p.Id == 2).IsActive = false;
        AddOrder(lines: new[] { (10, 1, 1, 10m, OrderLineStatus.Pending), (11, 2, 1, 2m, OrderLineStatus.Pending) });
        foreach (var l in _db.OrderLines) l.KitchenPrintedAt = DateTime.UtcNow;
        _db.SaveChanges();
        _db.ChangeTracker.Clear();

        var printed = await Mars().Handle(new SendMarsCommand(1), default);

        Assert.Equal(1, printed);
        await _network.Received(1).PrintAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Is<string>(c => !c.Contains("Mərkəz")), Arg.Any<CancellationToken>(), Arg.Any<PrinterLanguage>());
    }

    [Fact]
    public async Task March_is_refused_when_switched_off_for_a_finished_or_missing_order_or_when_nothing_is_waiting_in_the_kitchen()
    {
        AddOrder(1, lines: new[] { (10, 1, 1, 10m, OrderLineStatus.Pending) });
        await Assert.ThrowsAsync<BadRequestException>(() => Mars().Handle(new SendMarsCommand(1), default));        // not enabled

        MarsOn();
        AddOrder(2, OrderStatus.Paid, lines: new[] { (20, 1, 1, 10m, OrderLineStatus.Pending) });
        await Assert.ThrowsAsync<BadRequestException>(() => Mars().Handle(new SendMarsCommand(2), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Mars().Handle(new SendMarsCommand(99), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Mars().Handle(new SendMarsCommand(1), default));        // never printed to the kitchen
        await _network.DidNotReceiveWithAnyArgs().PrintAsync(default!, default, default!, default);
    }

    // ---- e-mailing a receipt ----

    private readonly IMediator _mediator = Substitute.For<IMediator>();
    private readonly IEmailService _email = Substitute.For<IEmailService>();
    private readonly ICompanyEmailSettingsRepository _emailSettings = Substitute.For<ICompanyEmailSettingsRepository>();

    private SendReceiptEmailCommandHandler Email() => new(_mediator, _email, _emailSettings, _user, NullLogger<SendReceiptEmailCommandHandler>.Instance);

    private static SendReceiptEmailCommand EmailCmd(string address = "  musteri@example.com ") => new(1, new SendReceiptEmailRequest { Email = address });

    private void Receipt(DateTime? paidAt)
        => _mediator.Send(Arg.Any<GetOrderReceiptQuery>(), Arg.Any<CancellationToken>()).Returns(new OrderReceiptResponse
        {
            ReceiptNumber = "R-1", RestaurantName = "Mərkəz <b>", PaidAt = paidAt, TotalAmount = 30m, GrandTotal = 28m, DiscountAmount = 2m,
            Lines = new List<OrderReceiptLineResponse> { new() { MenuItemName = "Plov & çay", Quantity = 3, LineTotal = 30m } },
        });

    [Fact]
    public async Task A_paid_receipt_is_mailed_to_the_trimmed_address_with_its_lines_and_totals_html_encoded()
    {
        Receipt(DateTime.UtcNow);
        _emailSettings.ExistsAsync(1, Arg.Any<CancellationToken>()).Returns(true);

        await Email().Handle(EmailCmd(), default);

        await _email.Received(1).SendAsync("musteri@example.com", Arg.Is<string>(s => s.Contains("R-1")),
            Arg.Is<string>(h => h.Contains("Plov &amp; ") && !h.Contains("Plov & ") && h.Contains("Mərkəz &lt;b&gt;") && h.Contains("28.00 AZN") && h.Contains("Endirim") && !h.Contains("ƏDV")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_receipt_is_not_mailed_before_it_is_paid_or_without_the_companys_mail_settings()
    {
        Receipt(null);
        _emailSettings.ExistsAsync(1, Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAsync<BadRequestException>(() => Email().Handle(EmailCmd(), default));

        Receipt(DateTime.UtcNow);
        _emailSettings.ExistsAsync(1, Arg.Any<CancellationToken>()).Returns(false);
        await Assert.ThrowsAsync<BadRequestException>(() => Email().Handle(EmailCmd(), default));
        await _email.DidNotReceiveWithAnyArgs().SendAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task A_mail_failure_is_reported_as_a_bad_request_without_leaking_the_cause()
    {
        Receipt(DateTime.UtcNow);
        _emailSettings.ExistsAsync(1, Arg.Any<CancellationToken>()).Returns(true);
        _email.SendAsync(default!, default!, default!, default).ReturnsForAnyArgs<Task>(_ => throw new InvalidOperationException("smtp: password wrong"));

        var ex = await Assert.ThrowsAsync<BadRequestException>(() => Email().Handle(EmailCmd(), default));

        Assert.DoesNotContain("password", ex.Message);
    }

    // ---- kitchen ticket ----

    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();

    private PrintKitchenTicketCommandHandler Ticket()
    {
        var real = new OrderRepository(_db);
        _orders.GetByIdAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(ci => real.GetByIdAsync(ci.ArgAt<int>(0), ci.ArgAt<int>(1), ci.ArgAt<CancellationToken>(2)));
        // The claim is an ExecuteUpdate in the database; here it simply accepts what it is given.
        _orders.ClaimKitchenLinesAsync(Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(ci => ci.Arg<IReadOnlyCollection<int>>().ToList());
        _orders.When(x => x.Update(Arg.Any<Order>())).Do(ci => real.Update(ci.Arg<Order>()));
        _orders.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(ci => real.SaveChangesAsync(ci.Arg<CancellationToken>()));
        return new(_orders, new PrinterRepository(_db), _network, new CompanySettingsRepository(_db), _user, _users,
            new OrderLineRepository(_db), new OrderPaymentRepository(_db));
    }

    private void Settings(Action<CompanySettings> tweak)
    {
        var s = new CompanySettings { CompanyId = 1 };
        tweak(s);
        _db.CompanySettings.Add(s);
        _db.SaveChanges();
    }

    [Theory]
    [InlineData(true, 4, true)]
    [InlineData(true, null, false)]
    [InlineData(false, 4, false)]
    public async Task The_ticket_names_the_number_of_guests_only_when_that_is_switched_on_and_known(bool shown, int? guests, bool printed)
    {
        Settings(s => s.KitchenShowGuestCount = shown);
        AddOrder(lines: new[] { (10, 1, 2, 10m, OrderLineStatus.Pending) });
        _db.Orders.Single().GuestCount = guests;
        _db.SaveChanges();

        await Ticket().Handle(new PrintKitchenTicketCommand(1, 1), default);

        await _network.Received(1).PrintAsync("10.0.0.1", 9100, Arg.Is<string>(c => c.Contains("Adam sayı: 4") == printed && c.Contains("Adam sayı") == printed), Arg.Any<CancellationToken>(), Arg.Any<PrinterLanguage>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_number_of_guests_is_on_the_ticket_until_the_company_switches_it_off(bool hasSettings)
    {
        if (hasSettings) Settings(_ => { });
        AddOrder(lines: new[] { (10, 1, 2, 10m, OrderLineStatus.Pending) });
        _db.Orders.Single().GuestCount = 4;
        _db.SaveChanges();

        await Ticket().Handle(new PrintKitchenTicketCommand(1, 1), default);

        await _network.Received(1).PrintAsync("10.0.0.1", 9100, Arg.Is<string>(c => c.Contains("Adam sayı: 4")), Arg.Any<CancellationToken>(), Arg.Any<PrinterLanguage>());
    }

    [Fact]
    public async Task The_ticket_of_a_printer_has_only_its_unprinted_lines_and_the_other_stations_lines_stay_for_their_printer()
    {
        AddOrder(lines: new[] { (10, 1, 2, 10m, OrderLineStatus.Pending), (11, 2, 1, 2m, OrderLineStatus.Pending), (12, 1, 1, 10m, OrderLineStatus.Cancelled) });

        var n = await Ticket().Handle(new PrintKitchenTicketCommand(1, 1), default);

        Assert.Equal(1, n);
        await _network.Received(1).PrintAsync("10.0.0.1", 9100, Arg.Is<string>(c => c.Contains("MƏTBƏX") && c.Contains("2 x Plov") && !c.Contains("Çay") && c.Contains("Masa 1") && c.Contains("Ofisiant: Aygün Əliyeva")), Arg.Any<CancellationToken>(), Arg.Any<PrinterLanguage>());
        Assert.NotNull(Fresh().Lines.Single(l => l.Id == 10).KitchenPrintedAt);
        Assert.Null(Fresh().Lines.Single(l => l.Id == 11).KitchenPrintedAt);
        Assert.Equal(0, await Ticket().Handle(new PrintKitchenTicketCommand(1, 1), default));                // sent once only
    }

    [Fact]
    public async Task Once_sent_a_second_portion_joins_the_line_the_kitchen_already_has()
    {
        AddOrder(lines: new[] { (10, 1, 1, 10m, OrderLineStatus.Pending) });
        await Ticket().Handle(new PrintKitchenTicketCommand(1, 1), default);
        _db.OrderLines.Add(new OrderLine { Id = 20, CompanyId = 1, OrderId = 1, MenuItemId = 1, Quantity = 1, UnitPrice = 10m, LineTotal = 10m });
        _db.SaveChanges();
        _db.ChangeTracker.Clear();

        var n = await Ticket().Handle(new PrintKitchenTicketCommand(1, 1), default);

        Assert.Equal(1, n);
        await _network.Received(2).PrintAsync("10.0.0.1", 9100, Arg.Is<string>(c => c.Contains("1 x Plov")), Arg.Any<CancellationToken>(), Arg.Any<PrinterLanguage>());
        await _network.DidNotReceive().PrintAsync("10.0.0.1", 9100, Arg.Is<string>(c => c.Contains("2 x Plov")), Arg.Any<CancellationToken>(), Arg.Any<PrinterLanguage>());
        var line = Assert.Single(Fresh().Lines);
        Assert.Equal((10, 2, 20m), (line.Id, line.Quantity, line.LineTotal));
        Assert.NotNull(line.KitchenPrintedAt);
    }

    [Theory]
    [InlineData("note")]
    [InlineData("price")]
    [InlineData("cooking")]
    [InlineData("paid")]
    public async Task Lines_that_are_not_alike_stay_apart(string difference)
    {
        AddOrder(lines: new[] { (10, 1, 1, 10m, OrderLineStatus.Pending), (20, 1, 1, 10m, OrderLineStatus.Pending) });
        var second = _db.OrderLines.Single(l => l.Id == 20);
        if (difference == "note") second.Note = "az duz";
        if (difference == "price") second.UnitPrice = 12m;
        if (difference == "cooking") _db.OrderLines.Single(l => l.Id == 10).Status = OrderLineStatus.InPreparation;
        if (difference == "paid")
        {
            var payment = new OrderPayment { Id = 1, CompanyId = 1, OrderId = 1, Method = PaymentMethod.Cash, Amount = 10m };
            payment.Lines.Add(new OrderPaymentLine { OrderLineId = 20, Quantity = 1, Amount = 10m });
            _db.OrderPayments.Add(payment);
        }
        _db.SaveChanges();
        _db.ChangeTracker.Clear();

        await Ticket().Handle(new PrintKitchenTicketCommand(1, 1), default);

        Assert.Equal(2, Fresh().Lines.Count);
    }

    [Fact]
    public async Task Nothing_is_printed_when_another_terminal_already_claimed_the_lines()
    {
        AddOrder(lines: new[] { (10, 1, 2, 10m, OrderLineStatus.Pending) });
        var handler = Ticket();
        _orders.ClaimKitchenLinesAsync(Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(new List<int>());

        Assert.Equal(0, await handler.Handle(new PrintKitchenTicketCommand(1, 1), default));

        await _network.DidNotReceiveWithAnyArgs().PrintAsync(default!, default, default!, default);
    }

    [Fact]
    public async Task Like_lines_are_grouped_only_when_the_company_asks_and_holds_and_set_parts_print_on_their_own()
    {
        Settings(s => s.PrintKitchenGroupQuantities = true);
        AddOrder(lines: new[] { (10, 1, 1, 10m, OrderLineStatus.Pending), (11, 1, 2, 10m, OrderLineStatus.Pending), (12, 1, 1, 10m, OrderLineStatus.Pending) });
        _db.OrderLines.Single(l => l.Id == 12).HoldUntilUtc = DateTime.UtcNow.AddMinutes(10);
        _db.OrderLines.Single(l => l.Id == 11).Note = "acı";
        _db.SaveChanges();
        _db.ChangeTracker.Clear();

        await Ticket().Handle(new PrintKitchenTicketCommand(1, 1), default);

        await _network.Received(1).PrintAsync("10.0.0.1", 9100, Arg.Is<string>(c =>
            c.Contains("1 x Plov") && c.Contains("2 x Plov") && c.Contains("Qeyd: acı") && c.Contains("GÖZLƏDƏ:")), Arg.Any<CancellationToken>(), Arg.Any<PrinterLanguage>());
    }

    [Fact]
    public async Task With_separate_tickets_each_line_gets_its_own_and_a_set_stays_with_its_parts()
    {
        Settings(s => s.PrintKitchenSeparateTickets = true);
        AddOrder(lines: new[] { (10, 1, 1, 10m, OrderLineStatus.Pending), (11, 1, 1, 10m, OrderLineStatus.Pending), (12, 3, 1, 30m, OrderLineStatus.Pending), (13, 1, 1, 0m, OrderLineStatus.Pending) });
        _db.OrderLines.Single(l => l.Id == 13).ParentLineId = 12;
        _db.SaveChanges();
        _db.ChangeTracker.Clear();

        var n = await Ticket().Handle(new PrintKitchenTicketCommand(1, 1), default);

        Assert.Equal(4, n);
        await _network.Received(3).PrintAsync("10.0.0.1", 9100, Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<PrinterLanguage>());
        await _network.Received(1).PrintAsync("10.0.0.1", 9100, Arg.Is<string>(c => c.Contains("Set menyu") && c.Contains("  > 1 x Plov")), Arg.Any<CancellationToken>(), Arg.Any<PrinterLanguage>());
    }

    [Fact]
    public async Task A_held_order_goes_to_the_kitchen_only_when_the_company_allows_it_and_the_ticket_says_do_not_prepare()
    {
        AddOrder(tweak: o => o.HoldUntilUtc = DateTime.UtcNow.AddMinutes(30), lines: new[] { (10, 1, 1, 10m, OrderLineStatus.Pending) });
        await Assert.ThrowsAnyAsync<Exception>(() => Ticket().Handle(new PrintKitchenTicketCommand(1, 1), default));

        Settings(s => s.PrintKitchenOnHold = true);
        await Ticket().Handle(new PrintKitchenTicketCommand(1, 1), default);

        await _network.Received(1).PrintAsync("10.0.0.1", 9100, Arg.Is<string>(c => c.Contains("GÖZLƏMƏDƏ — HAZIRLAMAYIN")), Arg.Any<CancellationToken>(), Arg.Any<PrinterLanguage>());
    }

    [Fact]
    public async Task With_waiter_confirmation_only_the_orders_own_waiters_code_prints_and_a_paid_order_is_not_asked()
    {
        Settings(s => s.WaiterConfirmWithPin = true);
        AddOrder(1, lines: new[] { (10, 1, 1, 10m, OrderLineStatus.Pending) });
        AddOrder(2, OrderStatus.Paid, lines: new[] { (20, 1, 1, 10m, OrderLineStatus.Pending) });
        _users.GetByCompanyAndCodeAsync(1, "1111", Arg.Any<CancellationToken>()).Returns(new User { Id = 70, IsActive = true });
        _users.GetByCompanyAndCodeAsync(1, "2222", Arg.Any<CancellationToken>()).Returns(new User { Id = 71, IsActive = true });       // another waiter
        _users.GetByCompanyAndCodeAsync(1, "3333", Arg.Any<CancellationToken>()).Returns(new User { Id = 70, IsActive = false });

        await Assert.ThrowsAsync<BadRequestException>(() => Ticket().Handle(new PrintKitchenTicketCommand(1, 1), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Ticket().Handle(new PrintKitchenTicketCommand(1, 1, "2222"), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Ticket().Handle(new PrintKitchenTicketCommand(1, 1, "3333"), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Ticket().Handle(new PrintKitchenTicketCommand(1, 1, "0000"), default));
        Assert.Equal(1, await Ticket().Handle(new PrintKitchenTicketCommand(1, 1, " 1111 "), default));
        Assert.Equal(1, await Ticket().Handle(new PrintKitchenTicketCommand(2, 1), default));
    }

    [Fact]
    public async Task The_chief_printer_gets_a_copy_unless_it_is_the_station_itself_and_a_broken_chief_printer_does_not_block_the_kitchen()
    {
        Settings(s => s.PrintChiefCopy = true);
        AddOrder(lines: new[] { (10, 1, 1, 10m, OrderLineStatus.Pending) });
        _network.PrintAsync(default!, default, default!, default).ReturnsForAnyArgs<Task>(ci => ci.ArgAt<string>(0) == "10.0.0.3" ? throw new InvalidOperationException("offline") : Task.CompletedTask);

        var n = await Ticket().Handle(new PrintKitchenTicketCommand(1, 1), default);

        Assert.Equal(1, n);
        await _network.Received(1).PrintAsync("10.0.0.3", 9100, Arg.Is<string>(c => c.Contains("ŞEF NÜSXƏSİ (Mətbəx)")), Arg.Any<CancellationToken>(), Arg.Any<PrinterLanguage>());
        Assert.NotNull(Fresh().Lines.Single().KitchenPrintedAt);

        _network.ClearReceivedCalls();
        _network.PrintAsync(default!, default, default!, default).ReturnsForAnyArgs(Task.CompletedTask);
        AddOrder(2, lines: new[] { (20, 3, 1, 30m, OrderLineStatus.Pending) });
        _db.MenuItems.Single(m => m.Id == 3).PrinterId = 3;
        _db.SaveChanges();
        await Ticket().Handle(new PrintKitchenTicketCommand(2, 3), default);                                     // the chief printer is the station: no copy
        await _network.DidNotReceive().PrintAsync("10.0.0.3", 9100, Arg.Is<string>(c => c.Contains("ŞEF")), Arg.Any<CancellationToken>(), Arg.Any<PrinterLanguage>());
    }

    [Fact]
    public async Task When_the_station_printer_fails_the_order_still_goes_to_the_kitchen_without_an_error()
    {
        AddOrder(lines: new[] { (10, 1, 1, 10m, OrderLineStatus.Pending) });
        _network.PrintAsync(default!, default, default!, default).ReturnsForAnyArgs<Task>(_ => throw new InvalidOperationException("offline"));
        var handler = Ticket();

        await handler.Handle(new PrintKitchenTicketCommand(1, 1), default);

        await _orders.DidNotReceive().ReleaseKitchenLinesAsync(Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_ticket_for_a_missing_order_or_a_missing_or_switched_off_printer_is_refused()
    {
        AddOrder(lines: new[] { (10, 1, 1, 10m, OrderLineStatus.Pending) });
        _db.Printers.Add(new Printer { Id = 9, CompanyId = 1, RestaurantId = 1, Name = "Köhnə", StationTypeId = 1, IpAddress = "10.0.0.9", IsActive = false });
        _db.SaveChanges();

        await Assert.ThrowsAnyAsync<Exception>(() => Ticket().Handle(new PrintKitchenTicketCommand(99, 1), default));
        await Assert.ThrowsAnyAsync<Exception>(() => Ticket().Handle(new PrintKitchenTicketCommand(1, 99), default));
        await Assert.ThrowsAnyAsync<Exception>(() => Ticket().Handle(new PrintKitchenTicketCommand(1, 9), default));
        await _network.DidNotReceiveWithAnyArgs().PrintAsync(default!, default, default!, default);
    }

    // ---- updating an order ----

    private UpdateOrderCommandHandler Update() =>
        new(new OrderRepository(_db), new RestaurantTableRepository(_db), new EmployeeRepository(_db), _user, _audit, NullLogger<UpdateOrderCommandHandler>.Instance);

    private static UpdateOrderCommand Upd(Action<UpdateOrderRequest>? tweak = null)
    {
        var r = new UpdateOrderRequest { Id = 1, RestaurantId = 1, TableId = 1, WaiterId = 2, Note = "  pəncərə yanı " };
        tweak?.Invoke(r);
        return new UpdateOrderCommand(r);
    }

    [Fact]
    public async Task Updating_an_order_changes_its_waiter_and_note_and_writes_an_audit_entry()
    {
        AddOrder(lines: new[] { (10, 1, 2, 10m, OrderLineStatus.Pending) });

        var r = await Update().Handle(Upd(), default);

        var o = Fresh();
        Assert.Equal((2, "pəncərə yanı"), (o.WaiterId, o.Note));
        Assert.Equal("Rəşad Quliyev", r.WaiterName);
        Assert.Equal(20m, r.TotalAmount);
        await _audit.Received(1).LogAsync(Arg.Is<AuditLogEntry>(e => e.EntityName == "Order" && e.ActionType == "Update"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_status_change_sets_or_clears_the_closing_time_and_an_unknown_status_is_refused()
    {
        AddOrder();

        await Update().Handle(Upd(r => r.Status = "cancelled"), default);
        Assert.NotNull(Fresh().ClosedAt);
        Assert.Equal(OrderStatus.Cancelled, Fresh().Status);

        await Update().Handle(Upd(r => r.Status = "Open"), default);
        Assert.Null(Fresh().ClosedAt);

        await Assert.ThrowsAnyAsync<Exception>(() => Update().Handle(Upd(r => r.Status = "lost"), default));
    }

    [Fact]
    public async Task An_order_cannot_be_moved_to_paid_by_an_update_and_a_paid_orders_status_cannot_change()
    {
        AddOrder(1);
        AddOrder(2, status: OrderStatus.Paid, tweak: o => o.ClosedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        await Assert.ThrowsAsync<BadRequestException>(() => Update().Handle(Upd(r => r.Status = "Paid"), default));
        Assert.NotEqual(OrderStatus.Paid, Fresh(1).Status);

        await Assert.ThrowsAsync<BadRequestException>(() => Update().Handle(Upd(r => { r.Id = 2; r.Status = "Open"; }), default));
        Assert.Equal(OrderStatus.Paid, Fresh(2).Status);

        // sending the unchanged status back (what the admin form does) is fine and keeps the closing time
        await Update().Handle(Upd(r => { r.Id = 2; r.Status = "Paid"; }), default);
        Assert.Equal(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), Fresh(2).ClosedAt);
    }

    [Fact]
    public async Task A_failing_audit_log_does_not_undo_the_order_update()
    {
        AddOrder();
        _audit.LogAsync(default!, default).ReturnsForAnyArgs<Task>(_ => throw new InvalidOperationException("log down"));

        await Update().Handle(Upd(), default);

        Assert.Equal(2, Fresh().WaiterId);
    }

    [Fact]
    public async Task An_update_with_a_missing_order_table_or_waiter_or_one_of_another_company_is_refused()
    {
        AddOrder();
        _db.Employees.Add(new Employee { Id = 9, CompanyId = 2, FirstName = "Başqa", LastName = "Şirkət", DepartmentId = 1, PositionId = 1, RestaurantId = 1 });
        _db.SaveChanges();

        await Assert.ThrowsAnyAsync<Exception>(() => Update().Handle(Upd(r => r.Id = 99), default));
        await Assert.ThrowsAnyAsync<Exception>(() => Update().Handle(Upd(r => r.TableId = 99), default));
        await Assert.ThrowsAnyAsync<Exception>(() => Update().Handle(Upd(r => r.WaiterId = 99), default));
        await Assert.ThrowsAnyAsync<Exception>(() => Update().Handle(Upd(r => r.WaiterId = 9), default));
        Assert.Equal(1, Fresh().WaiterId);
    }

    [Fact]
    public async Task An_order_cannot_be_moved_to_a_table_of_another_branch_by_naming_a_different_branch()
    {
        AddOrder();

        // Table 2 belongs to branch 2, but the request says branch 1 (or an unknown branch).
        await Assert.ThrowsAsync<BadRequestException>(() => Update().Handle(Upd(r => { r.TableId = 2; r.RestaurantId = 1; }), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Update().Handle(Upd(r => { r.TableId = 1; r.RestaurantId = 999; }), default));

        var o = Fresh();
        Assert.Equal((1, 1), (o.TableId, o.RestaurantId));
        await Update().Handle(Upd(r => { r.TableId = 2; r.RestaurantId = 2; }), default);
        Assert.Equal((2, 2), (Fresh().TableId, Fresh().RestaurantId));
    }
}
