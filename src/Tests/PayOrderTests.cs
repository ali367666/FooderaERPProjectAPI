using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Orders.Commands.Pay;
using Application.Orders.Dtos.Request;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using Xunit;

namespace Tests;

public class PayOrderTests
{
    private sealed class Fixture
    {
        public IOrderRepository Orders = Substitute.For<IOrderRepository>();
        public IRecipeStockDeductionService Stock = Substitute.For<IRecipeStockDeductionService>();
        public ICurrentUserService User = Substitute.For<ICurrentUserService>();
        public IOrderPaymentRepository Payments = Substitute.For<IOrderPaymentRepository>();
        public IOrderPaymentService PaymentService = Substitute.For<IOrderPaymentService>();
        public ICounterpartyRepository Counterparties = Substitute.For<ICounterpartyRepository>();
        public ICompanySettingsRepository Settings = Substitute.For<ICompanySettingsRepository>();

        public Fixture(Order? order, bool kitchenApproval = true)
        {
            Orders.GetByIdWithLinesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(order);
            User.IsSuperAdmin.Returns(false);
            User.CompanyId.Returns(1);
            Settings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new CompanySettings { KitchenApprovalRequired = kitchenApproval });
        }

        public PayOrderCommandHandler Handler() => new(Orders, Stock, User, Payments, PaymentService, Counterparties, Settings);
    }

    private static MenuItem Item(PreparationType type = PreparationType.None) =>
        new() { Id = 1, Name = "Tea", Price = 5m, PreparationType = type };

    private static OrderLine Line(int id, int qty, decimal price, PreparationType type = PreparationType.None, OrderLineStatus status = OrderLineStatus.Pending) =>
        new() { Id = id, Quantity = qty, UnitPrice = price, MenuItem = Item(type), MenuItemId = 1, PreparationType = type, Status = status };

    private static Order Ready(params OrderLine[] lines) =>
        new() { Id = 10, CompanyId = 1, Status = OrderStatus.Ready, Lines = lines.ToList() };

    private static PayOrderCommand Cmd(string method, decimal paid) =>
        new(10, new PayOrderRequest { PaymentMethod = method, PaidAmount = paid });

    [Fact]
    public async Task Paying_in_cash_closes_the_order_and_returns_the_change()
    {
        var order = Ready(Line(1, 2, 5m), Line(2, 1, 3m)); // 13
        var f = new Fixture(order);

        var response = await f.Handler().Handle(Cmd("Cash", 20m), default);

        Assert.True(order.IsPaid);
        Assert.Equal(OrderStatus.Paid, order.Status);
        Assert.Equal(13m, order.TotalAmount);
        Assert.Equal(7m, order.ChangeAmount);
        Assert.NotNull(order.ReceiptNumber);
        Assert.Equal("Paid", response.Status);
        await f.Orders.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Cancelled_lines_are_not_charged()
    {
        var order = Ready(Line(1, 2, 5m), Line(2, 1, 3m, status: OrderLineStatus.Cancelled));
        var f = new Fixture(order);

        await f.Handler().Handle(Cmd("Cash", 10m), default);

        Assert.Equal(10m, order.TotalAmount);
    }

    [Fact]
    public async Task Discount_and_service_charge_move_the_total()
    {
        var order = Ready(Line(1, 2, 10m)); // 20
        order.DiscountAmount = 5m;
        order.ServiceChargeAmount = 2m;
        var f = new Fixture(order);

        await f.Handler().Handle(Cmd("Cash", 17m), default);

        Assert.Equal(17m, order.TotalAmount);
    }

    [Fact]
    public async Task A_discount_larger_than_the_bill_never_makes_it_negative()
    {
        var order = Ready(Line(1, 1, 5m));
        order.DiscountAmount = 50m;
        var f = new Fixture(order);

        await f.Handler().Handle(Cmd("Cash", 0m), default);

        Assert.Equal(0m, order.TotalAmount);
    }

    [Fact]
    public async Task Paying_less_than_the_total_is_refused()
    {
        var order = Ready(Line(1, 2, 5m));
        var f = new Fixture(order);

        await Assert.ThrowsAsync<BadRequestException>(() => f.Handler().Handle(Cmd("Cash", 9.99m), default));
        Assert.False(order.IsPaid);
        await f.Orders.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_already_paid_order_cannot_be_paid_again()
    {
        var order = Ready(Line(1, 1, 5m));
        order.IsPaid = true;
        var f = new Fixture(order);

        await Assert.ThrowsAsync<BadRequestException>(() => f.Handler().Handle(Cmd("Cash", 5m), default));
    }

    [Fact]
    public async Task An_order_of_another_company_looks_like_it_does_not_exist()
    {
        var order = Ready(Line(1, 1, 5m));
        order.CompanyId = 2;
        var f = new Fixture(order);

        await Assert.ThrowsAsync<NotFoundException>(() => f.Handler().Handle(Cmd("Cash", 5m), default));
    }

    [Fact]
    public async Task A_missing_order_is_not_found()
    {
        var f = new Fixture(null);
        await Assert.ThrowsAsync<NotFoundException>(() => f.Handler().Handle(Cmd("Cash", 5m), default));
    }

    [Fact]
    public async Task With_kitchen_approval_an_order_still_in_preparation_cannot_be_paid()
    {
        var order = Ready(Line(1, 1, 5m));
        order.Status = OrderStatus.InPreparation;
        var f = new Fixture(order, kitchenApproval: true);

        await Assert.ThrowsAsync<BadRequestException>(() => f.Handler().Handle(Cmd("Cash", 5m), default));
    }

    [Fact]
    public async Task Without_kitchen_approval_an_order_in_preparation_can_be_paid()
    {
        var order = Ready(Line(1, 1, 5m));
        order.Status = OrderStatus.InPreparation;
        var f = new Fixture(order, kitchenApproval: false);

        await f.Handler().Handle(Cmd("Cash", 5m), default);

        Assert.True(order.IsPaid);
    }

    [Fact]
    public async Task Paying_ends_a_running_table_rental_timer()
    {
        var order = Ready(Line(1, 1, 5m));
        order.TableRentalStartedAt = DateTime.UtcNow.AddHours(-1);
        var f = new Fixture(order);

        await f.Handler().Handle(Cmd("Cash", 5m), default);

        Assert.NotNull(order.TableRentalStoppedAt);
        Assert.Null(order.TableRentalPausedAt);
    }

    [Fact]
    public async Task Paying_ends_a_paused_timer_where_it_paused()
    {
        var order = Ready(Line(1, 1, 5m));
        var paused = DateTime.UtcNow.AddMinutes(-10);
        order.TableRentalStartedAt = DateTime.UtcNow.AddHours(-1);
        order.TableRentalPausedAt = paused;
        var f = new Fixture(order);

        await f.Handler().Handle(Cmd("Cash", 5m), default);

        Assert.Equal(paused, order.TableRentalStoppedAt);
        Assert.Null(order.TableRentalPausedAt);
    }

    [Fact]
    public async Task An_unknown_payment_method_is_refused()
    {
        var f = new Fixture(Ready(Line(1, 1, 5m)));
        await Assert.ThrowsAsync<BadRequestException>(() => f.Handler().Handle(Cmd("Bitcoin", 5m), default));
    }

    [Fact]
    public async Task Selling_on_credit_needs_a_customer()
    {
        var f = new Fixture(Ready(Line(1, 1, 5m)));
        await Assert.ThrowsAsync<BadRequestException>(() => f.Handler().Handle(Cmd("Credit", 0m), default));
    }

    [Fact]
    public async Task Selling_on_credit_adds_the_total_to_the_customers_debt_and_pays_nothing()
    {
        var customer = new Counterparty { Id = 4, Name = "Regular", CurrentDebtAmount = 10m };
        var order = Ready(Line(1, 2, 5m));
        order.CounterpartyId = 4;
        order.Counterparty = customer;
        var f = new Fixture(order);

        await f.Handler().Handle(Cmd("Credit", 0m), default);

        Assert.Equal(20m, customer.CurrentDebtAmount);
        Assert.Equal(0m, order.PaidAmount);
        await f.Counterparties.Received(1).AddDebtEntryAsync(
            Arg.Is<CounterpartyDebtEntry>(e => e.Amount == 10m && e.BalanceAfter == 20m && e.Type == CounterpartyDebtEntryType.CreditSale),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_bill_with_earlier_part_payments_is_settled_by_the_part_payment_service()
    {
        var order = Ready(Line(1, 2, 5m));
        var f = new Fixture(order);
        f.Payments.AnyForOrderAsync(10, Arg.Any<CancellationToken>()).Returns(true);

        await f.Handler().Handle(Cmd("Cash", 4m), default);

        await f.PaymentService.ReceivedWithAnyArgs(1).PayAsync(default!, default, default, default, default, default, default, default, default, default);
        Assert.False(order.IsPaid); // the service closes it, not this handler
    }

    [Fact]
    public async Task Items_that_do_not_go_to_the_kitchen_leave_the_stock_when_paid()
    {
        var plain = Line(1, 1, 5m, PreparationType.None);
        var cooked = Line(2, 1, 8m, PreparationType.Kitchen);
        var order = Ready(plain, cooked);
        var f = new Fixture(order);

        await f.Handler().Handle(Cmd("Cash", 13m), default);

        await f.Stock.Received(1).DeductForOrderLineAsync(plain, Arg.Any<CancellationToken>());
        await f.Stock.DidNotReceive().DeductForOrderLineAsync(cooked, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_table_is_freed_after_payment()
    {
        var order = Ready(Line(1, 1, 5m));
        order.Table = new RestaurantTable { Id = 3, Name = "T3", IsOccupied = true };
        var f = new Fixture(order);

        await f.Handler().Handle(Cmd("Cash", 5m), default);

        Assert.False(order.Table.IsOccupied);
    }
}
