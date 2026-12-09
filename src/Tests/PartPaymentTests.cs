using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Orders.Commands.PayPart;
using Application.Orders.Dtos.Request;
using Application.Orders.Services;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using Table = Domain.Entities.RestaurantTable;

namespace Tests;

public class PartPaymentTests
{
    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();
    private readonly IOrderPaymentRepository _payments = Substitute.For<IOrderPaymentRepository>();
    private readonly IRecipeStockDeductionService _stock = Substitute.For<IRecipeStockDeductionService>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly ICounterpartyRepository _counterparties = Substitute.For<ICounterpartyRepository>();
    private readonly ICompanySettingsRepository _settings = Substitute.For<ICompanySettingsRepository>();
    private readonly Order _order;
    private readonly OrderLine _tea;      // 2 x 5 = 10
    private readonly OrderLine _bread;    // 1 x 3 = 3
    private readonly Table _table = new() { Id = 1, IsOccupied = true };

    public PartPaymentTests()
    {
        _user.CompanyId.Returns(1);
        _user.UserId.Returns(5);
        _settings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new CompanySettings { KitchenApprovalRequired = true });
        _payments.GetByOrderIdAsync(10, Arg.Any<CancellationToken>()).Returns(new List<OrderPayment>());
        _counterparties.GetByIdAsync(9, 1, Arg.Any<CancellationToken>()).Returns(new Counterparty { Id = 9, IsBank = true, IsActive = true });

        _tea = Line(1, 2, 5m);
        _bread = Line(2, 1, 3m);
        _order = new Order { Id = 10, CompanyId = 1, Status = OrderStatus.Ready, Table = _table, Lines = new List<OrderLine> { _tea, _bread } };
    }

    private static OrderLine Line(int id, int qty, decimal price, PreparationType type = PreparationType.None, int unitId = 0) =>
        new()
        {
            Id = id, Quantity = qty, UnitPrice = price, MenuItemId = id, PreparationType = type, Status = OrderLineStatus.Pending,
            MenuItem = new MenuItem { Id = id, Name = "Item" + id, Price = price, PreparationType = type, UnitId = unitId }
        };

    private OrderPaymentService Service() => new(_orders, _payments, _stock, _user, _counterparties, _settings,
        NullLogger<OrderPaymentService>.Instance);

    private Task<PartPaymentResult> Pay(
        IReadOnlyList<PartPaymentLine>? lines = null, decimal? amount = null, PaymentMethod method = PaymentMethod.Cash,
        decimal received = 0, int? bankId = null, PaymentMethod? remainder = null, int? remainderBank = null)
        => Service().PayAsync(_order, lines, amount, method, received, false, bankId, default, remainder, remainderBank);

    // ---- paying for chosen items ----

    [Fact]
    public async Task Paying_for_one_item_takes_its_share_and_leaves_the_order_open()
    {
        var r = await Pay(new[] { new PartPaymentLine(2, 1) }, received: 5);

        Assert.Equal(3m, r.Payment.Amount);
        Assert.Equal(2m, r.Payment.ChangeAmount);
        Assert.False(r.OrderClosed);
        Assert.Equal(10m, r.RemainingAmount);
        Assert.Equal(OrderStatus.Ready, _order.Status);
        Assert.False(_order.IsPaid);
        var line = Assert.Single(r.Payment.Lines);
        Assert.Equal((2, 1, 3m), (line.OrderLineId, line.Quantity, line.Amount));
        await _payments.Received(1).AddAsync(r.Payment, Arg.Any<CancellationToken>());
        Assert.True(_table.IsOccupied);
    }

    [Fact]
    public async Task The_last_part_closes_the_order_frees_the_table_and_sums_every_payment()
    {
        var first = await Pay(new[] { new PartPaymentLine(2, 1) }, received: 5);
        _payments.GetByOrderIdAsync(10, Arg.Any<CancellationToken>()).Returns(new List<OrderPayment> { first.Payment });

        var last = await Pay(received: 10);

        Assert.True(last.OrderClosed);
        Assert.Equal(10m, last.Payment.Amount);
        Assert.Equal(0m, last.RemainingAmount);
        Assert.True(_order.IsPaid);
        Assert.Equal(OrderStatus.Paid, _order.Status);
        Assert.Equal(13m, _order.TotalAmount);
        Assert.Equal(15m, _order.PaidAmount);      // 5 handed over + 10
        Assert.Equal(2m, _order.ChangeAmount);
        Assert.NotNull(_order.ReceiptNumber);
        Assert.NotNull(_order.ClosedAt);
        Assert.False(_table.IsOccupied);
        await _orders.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Paying_everything_at_once_without_choosing_items_closes_the_order()
    {
        var r = await Pay(received: 13);

        Assert.True(r.OrderClosed);
        Assert.Equal(13m, r.Payment.Amount);
        Assert.Equal(2, r.Payment.Lines.Count);
    }

    [Fact]
    public async Task A_discount_lowers_every_share_proportionally()
    {
        _order.DiscountAmount = 1.3m;       // 10%

        var r = await Pay(new[] { new PartPaymentLine(1, 2) }, received: 20);

        Assert.Equal(9m, r.Payment.Amount);
        Assert.Equal(2.7m, r.RemainingAmount);
    }

    [Fact]
    public async Task Wrong_items_or_quantities_are_refused()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Pay(new[] { new PartPaymentLine(99, 1) }, received: 50));
        await Assert.ThrowsAsync<BadRequestException>(() => Pay(new[] { new PartPaymentLine(1, 0) }, received: 50));
        await Assert.ThrowsAsync<BadRequestException>(() => Pay(new[] { new PartPaymentLine(1, 3) }, received: 50));

        await _payments.DidNotReceive().AddAsync(Arg.Any<OrderPayment>(), Arg.Any<CancellationToken>());
        await _orders.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_line_already_paid_cannot_be_paid_twice()
    {
        var done = new OrderPayment { Amount = 3, Lines = { new OrderPaymentLine { OrderLineId = 2, Quantity = 1, Amount = 3 } } };
        _payments.GetByOrderIdAsync(10, Arg.Any<CancellationToken>()).Returns(new List<OrderPayment> { done });

        await Assert.ThrowsAsync<BadRequestException>(() => Pay(new[] { new PartPaymentLine(2, 1) }, received: 50));
    }

    [Fact]
    public async Task Items_sold_by_weight_cannot_be_split()
    {
        var cheese = Line(3, 500, 8m, unitId: (int)UnitOfMeasure.Kg);   // 500 g
        _order.Lines.Add(cheese);

        await Assert.ThrowsAsync<BadRequestException>(() => Pay(new[] { new PartPaymentLine(3, 200) }, received: 50));
    }

    [Fact]
    public async Task Gift_lines_never_hold_the_order_open()
    {
        _tea.IsGift = true;      // costs nothing
        var r = await Pay(new[] { new PartPaymentLine(2, 1) }, received: 3);

        Assert.True(r.OrderClosed);
        Assert.Equal(3m, r.Payment.Amount);
    }

    // ---- paying a sum ----

    [Fact]
    public async Task Paying_a_sum_by_card_needs_a_valid_bank_and_leaves_the_rest()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Pay(amount: 5, method: PaymentMethod.Card));
        await Assert.ThrowsAsync<BadRequestException>(() => Pay(amount: 5, method: PaymentMethod.Card, bankId: 77));

        var r = await Pay(amount: 5, method: PaymentMethod.Card, bankId: 9);

        Assert.Equal(5m, r.Payment.Amount);
        Assert.Equal(9, r.Payment.BankCounterpartyId);
        Assert.Equal(5m, r.Payment.ReceivedAmount);
        Assert.Equal(0m, r.Payment.ChangeAmount);
        Assert.Equal(8m, r.RemainingAmount);
        Assert.Empty(r.Payment.Lines);
        Assert.False(r.OrderClosed);
    }

    [Fact]
    public async Task A_sum_larger_than_whats_left_is_capped_and_closes_the_order()
    {
        var r = await Pay(amount: 100, received: 100);

        Assert.Equal(13m, r.Payment.Amount);
        Assert.Equal(87m, r.Payment.ChangeAmount);
        Assert.True(r.OrderClosed);
        Assert.Equal(OrderStatus.Paid, _order.Status);
    }

    [Fact]
    public async Task A_sum_must_be_positive_and_something_must_be_left_to_pay()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Pay(amount: 0, received: 5));
        await Assert.ThrowsAsync<BadRequestException>(() => Pay(amount: -1, received: 5));

        _payments.GetByOrderIdAsync(10, Arg.Any<CancellationToken>()).Returns(new List<OrderPayment> { new() { Amount = 13 } });
        await Assert.ThrowsAsync<BadRequestException>(() => Pay(amount: 5, received: 5));
    }

    // ---- cash, service charge, two methods, credit ----

    [Fact]
    public async Task Cash_below_the_share_is_refused()
    {
        var ex = await Assert.ThrowsAsync<BadRequestException>(() => Pay(received: 12));
        Assert.Contains("az ola bilməz", ex.Message);
    }

    [Fact]
    public async Task The_service_charge_is_added_to_the_payment_that_closes_the_order()
    {
        _order.ServiceChargeAmount = 1m;

        await Assert.ThrowsAsync<BadRequestException>(() => Pay(received: 13));
        var r = await Pay(received: 14);

        Assert.Equal(13m, r.Payment.Amount);
        Assert.Equal(1m, r.Payment.ServiceChargeAmount);
        Assert.Equal(0m, r.Payment.ChangeAmount);
        Assert.Equal(14m, _order.TotalAmount);
    }

    [Fact]
    public async Task A_share_can_be_split_between_cash_and_card()
    {
        var r = await Pay(method: PaymentMethod.Cash, received: 5, bankId: null, remainder: PaymentMethod.Card, remainderBank: 9);

        Assert.Equal(5m, r.Payment.Amount);
        Assert.Equal(PaymentMethod.Cash, r.Payment.Method);
        var rest = Assert.Single(r.RemainderPayments!);
        Assert.Equal((PaymentMethod.Card, 8m, 9), (rest.Method, rest.Amount, rest.BankCounterpartyId));
        await _payments.Received(2).AddAsync(Arg.Any<OrderPayment>(), Arg.Any<CancellationToken>());
        Assert.True(r.OrderClosed);
        Assert.Equal(13m, _order.PaidAmount);
        Assert.Equal(0m, _order.ChangeAmount);
        Assert.Equal(9, _order.BankCounterpartyId);
    }

    [Fact]
    public async Task The_other_method_must_differ_and_cannot_be_credit()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Pay(received: 5, remainder: PaymentMethod.Cash));
        await Assert.ThrowsAsync<BadRequestException>(() => Pay(received: 5, remainder: PaymentMethod.Credit));
    }

    [Fact]
    public async Task Credit_needs_a_customer_and_adds_to_their_debt()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Pay(method: PaymentMethod.Credit));

        var customer = new Counterparty { Id = 3, CurrentDebtAmount = 100m };
        _order.CounterpartyId = 3;
        _order.Counterparty = customer;

        var r = await Pay(method: PaymentMethod.Credit);

        Assert.Equal(113m, customer.CurrentDebtAmount);
        Assert.Equal(0m, r.Payment.ReceivedAmount);
        Assert.True(r.OrderClosed);
        Assert.Equal(0m, _order.PaidAmount);
        await _counterparties.Received(1).AddDebtEntryAsync(
            Arg.Is<CounterpartyDebtEntry>(e => e.Amount == 13m && e.BalanceAfter == 113m && e.OrderId == 10), Arg.Any<CancellationToken>());
    }

    // ---- who may pay and when ----

    [Fact]
    public async Task A_paid_order_or_an_unready_order_blocks_payment()
    {
        _order.Status = OrderStatus.Open;
        await Assert.ThrowsAsync<BadRequestException>(() => Pay(received: 50));

        _order.Status = OrderStatus.Paid;
        await Assert.ThrowsAsync<BadRequestException>(() => Pay(received: 50));

        await _payments.DidNotReceive().AddAsync(Arg.Any<OrderPayment>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Without_kitchen_approval_an_open_order_may_be_paid()
    {
        _settings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new CompanySettings { KitchenApprovalRequired = false });
        _order.Status = OrderStatus.Open;

        Assert.True((await Pay(received: 13)).OrderClosed);
    }

    [Fact]
    public async Task Table_rental_is_part_of_the_final_payment()
    {
        _order.TableRentalAmount = 7m;

        var r = await Pay(received: 20);

        Assert.Equal(20m, r.Payment.Amount);
        Assert.Equal(20m, _order.TotalAmount);
    }

    // ---- stock ----

    [Fact]
    public async Task On_the_final_payment_only_items_that_skip_the_kitchen_leave_the_stock()
    {
        var kitchen = Line(3, 1, 4m, PreparationType.Kitchen);
        _order.Lines.Add(kitchen);

        await Pay(new[] { new PartPaymentLine(2, 1) }, received: 3);
        await _stock.DidNotReceiveWithAnyArgs().DeductForOrderLineAsync(default!, default);

        _payments.GetByOrderIdAsync(10, Arg.Any<CancellationToken>()).Returns(new List<OrderPayment>
        {
            new() { Amount = 3, Lines = { new OrderPaymentLine { OrderLineId = 2, Quantity = 1, Amount = 3 } } }
        });
        await Pay(received: 14);

        await _stock.Received(1).DeductForOrderLineAsync(_tea, Arg.Any<CancellationToken>());
        await _stock.Received(1).DeductForOrderLineAsync(_bread, Arg.Any<CancellationToken>());
        await _stock.DidNotReceive().DeductForOrderLineAsync(kitchen, Arg.Any<CancellationToken>());
    }

    // ---- the handler on top ----

    private Task<Application.Orders.Dtos.PartPaymentResponse> Handle(Action<PayOrderPartRequest>? tweak = null, int orderId = 10)
    {
        var service = Substitute.For<IOrderPaymentService>();
        var req = new PayOrderPartRequest { PaymentMethod = "Cash", PaidAmount = 10 };
        tweak?.Invoke(req);
        _orders.GetByIdWithLinesAsync(10, Arg.Any<CancellationToken>()).Returns(_order);
        service.PayAsync(default!, default, default, default, default, default, default, default,
                default, default)
            .ReturnsForAnyArgs(new PartPaymentResult(
                new OrderPayment { Id = 4, Amount = 5, Method = PaymentMethod.Cash, ChangeAmount = 1 }, false, 8m,
                new[] { new OrderPayment { Amount = 2, Method = PaymentMethod.Card, ServiceChargeAmount = 0.5m } }));
        return new PayOrderPartCommandHandler(_orders, service, _user).Handle(new PayOrderPartCommand(orderId, req), default);
    }

    [Fact]
    public async Task The_handler_reports_every_method_taken_and_what_is_left()
    {
        var r = await Handle();

        Assert.Equal(4, r.PaymentId);
        Assert.Equal(7m, r.Amount);
        Assert.Equal(1m, r.ChangeAmount);
        Assert.False(r.OrderClosed);
        Assert.Equal(8m, r.RemainingAmount);
        Assert.Equal(new[] { ("Cash", 5m), ("Card", 2.5m) }, r.Parts.Select(p => (p.Method, p.Amount)));
    }

    [Fact]
    public async Task The_handler_refuses_a_foreign_order_and_unknown_methods()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Handle(orderId: 99));

        _order.CompanyId = 2;
        await Assert.ThrowsAsync<NotFoundException>(() => Handle());
        _order.CompanyId = 1;

        await Assert.ThrowsAsync<BadRequestException>(() => Handle(r => r.PaymentMethod = "Bitcoin"));
        await Assert.ThrowsAsync<BadRequestException>(() => Handle(r => r.RemainderPaymentMethod = "Bitcoin"));
    }
}
