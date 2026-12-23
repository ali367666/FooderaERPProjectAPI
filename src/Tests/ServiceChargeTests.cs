using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.CompanySettings.Commands.Update;
using Application.CompanySettings.Dtos;
using Application.Common.Helpers;
using Application.Discounts.Commands.SetManual;
using Application.OrderLines.Commands.Update;
using Application.Order.Dtos.Request;
using Application.Orders.Commands.Create;
using Application.Orders.Commands.Pay;
using Application.Orders.Commands.SetServiceCharge;
using Application.Orders.Dtos;
using Application.Orders.Dtos.Request;
using Application.Orders.Mapping;
using Application.Orders.Services;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>The percentage service charge: set by the company, kept on the order, following the bill until it is paid.</summary>
public class ServiceChargeTests
{
    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();
    private readonly IOrderPaymentRepository _payments = Substitute.For<IOrderPaymentRepository>();
    private readonly IRecipeStockDeductionService _stock = Substitute.For<IRecipeStockDeductionService>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly ICounterpartyRepository _counterparties = Substitute.For<ICounterpartyRepository>();
    private readonly ICompanySettingsRepository _settings = Substitute.For<ICompanySettingsRepository>();
    private readonly IDiscountRepository _discounts = Substitute.For<IDiscountRepository>();
    private readonly List<OrderPayment> _paid = new();
    private readonly OrderLine _plov = Line(1, 2, 10m);
    private readonly OrderLine _tea = Line(2, 1, 5m);
    private readonly Order _order;

    public ServiceChargeTests()
    {
        _user.CompanyId.Returns(1);
        _user.UserId.Returns(5);
        _settings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new CompanySettings { ServiceChargePercent = 10m });
        _order = new Order
        {
            Id = 10, CompanyId = 1, Status = OrderStatus.Ready, TotalAmount = 25m, ServiceChargePercent = 10m, ServiceChargeAmount = 2.5m,
            Lines = new List<OrderLine> { _plov, _tea },
        };
        _orders.GetByIdAsync(10, 1, Arg.Any<CancellationToken>()).Returns(_order);
        _orders.GetByIdWithLinesAsync(10, 1, Arg.Any<CancellationToken>()).Returns(_order);
        _orders.GetByIdWithLinesAsync(10, Arg.Any<CancellationToken>()).Returns(_order);
        _payments.GetByOrderIdAsync(10, Arg.Any<CancellationToken>()).Returns(_ => _paid.ToList());
        _payments.AnyForOrderAsync(10, Arg.Any<CancellationToken>()).Returns(_ => _paid.Count > 0);
        _payments.When(x => x.AddAsync(Arg.Any<OrderPayment>(), Arg.Any<CancellationToken>())).Do(c => _paid.Add(c.Arg<OrderPayment>()));
        _discounts.GetDiscountExcludedMenuItemIdsAsync(1, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new HashSet<int>());
    }

    private static OrderLine Line(int id, int qty, decimal price) => new()
    {
        Id = id, OrderId = 10, MenuItemId = id, Quantity = qty, UnitPrice = price, LineTotal = qty * price, Status = OrderLineStatus.Ready,
        MenuItem = new MenuItem { Id = id, Name = "Item" + id, Price = price },
    };

    private OrderPaymentService Service() => new(_orders, _payments, _stock, _user, _counterparties, _settings, NullLogger<OrderPaymentService>.Instance);

    private Task<OrderResponse> PayAll(decimal paid) =>
        new PayOrderCommandHandler(_orders, _stock, _user, _payments, Service(), _counterparties, _settings)
            .Handle(new PayOrderCommand(10, new PayOrderRequest { PaymentMethod = "Cash", PaidAmount = paid }), default);

    // ---- opening ----

    private async Task<Order> Open(RestaurantTableType type = RestaurantTableType.Masa, bool delivery = false, bool takeAway = false)
    {
        var tables = Substitute.For<IRestaurantTableRepository>();
        tables.GetByIdAsync(3, 1, Arg.Any<CancellationToken>()).Returns(new RestaurantTable { Id = 3, CompanyId = 1, RestaurantId = 2, Name = "T", Type = type });
        var employees = Substitute.For<IEmployeeRepository>();
        employees.GetByIdAsync(8, 1, Arg.Any<CancellationToken>()).Returns(new Employee { Id = 8, CompanyId = 1, FirstName = "A", LastName = "B" });
        Order? saved = null;
        _orders.When(x => x.AddAsync(Arg.Any<Order>(), Arg.Any<CancellationToken>())).Do(c => saved = c.Arg<Order>());

        await new CreateOrderCommandHandler(_orders, tables, employees, _user, Substitute.For<IAuditLogService>(), _settings, NullLogger<CreateOrderCommandHandler>.Instance)
            .Handle(new CreateOrderCommand(new CreateOrderRequest { RestaurantId = 2, TableId = 3, WaiterId = 8, IsDelivery = delivery, IsTakeAway = takeAway }), default);
        return saved!;
    }

    [Fact]
    public async Task An_order_at_a_table_takes_the_companys_percentage()
    {
        var order = await Open();
        Assert.Equal(10m, order.ServiceChargePercent);
        Assert.Null(order.ServiceChargeAmount);   // nothing ordered yet
    }

    [Fact]
    public async Task Deliveries_and_take_aways_go_without_it()
    {
        Assert.Null((await Open(delivery: true)).ServiceChargePercent);
        Assert.Null((await Open(takeAway: true)).ServiceChargePercent);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    public async Task Without_the_setting_an_order_has_no_service_charge(int? percent)
    {
        _settings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new CompanySettings { ServiceChargePercent = percent });
        Assert.Null((await Open()).ServiceChargePercent);
    }

    // ---- following the bill ----

    [Fact]
    public void Recalculating_again_and_again_gives_the_same_charge()
    {
        _order.DiscountAmount = 5m;
        Assert.True(OrderTotals.Apply(_order, 25m));
        for (var i = 0; i < 5; i++)
            Assert.False(OrderTotals.Apply(_order, 25m));

        Assert.Equal((20m, 2m), (_order.TotalAmount, _order.ServiceChargeAmount));
    }

    [Theory]
    [InlineData(0.05, 10, 0.01)]
    [InlineData(33.33, 12.5, 4.17)]
    [InlineData(-3, 10, 0)]
    public void The_charge_is_rounded_to_the_qepik_and_never_negative(decimal net, decimal percent, decimal expected) =>
        Assert.Equal(expected, OrderTotals.ServiceCharge(net, percent));

    [Fact]
    public async Task Changing_a_line_moves_the_charge_and_the_response_carries_it()
    {
        var lines = Substitute.For<IOrderLineRepository>();
        lines.GetByIdAsync(1, 1, Arg.Any<CancellationToken>()).Returns(_plov);
        _plov.Status = OrderLineStatus.Pending;
        _order.Status = OrderStatus.Open;

        var r = await new UpdateOrderLineCommandHandler(lines, _orders, _stock, _user, Substitute.For<IAuditLogService>(),
                NullLogger<UpdateOrderLineCommandHandler>.Instance, Substitute.For<IMenuItemSetComponentRepository>(), Substitute.For<IMenuItemRepository>(),
                _settings, _discounts, Substitute.For<IOrderCancellationRepository>())
            .Handle(new UpdateOrderLineCommand(new UpdateOrderLineRequest { Id = 1, Quantity = 3 }), default);

        Assert.Equal((35m, 3.5m, 10m, 38.5m), (r.TotalAmount, r.ServiceChargeAmount, r.ServiceChargePercent, r.GrandTotal));
    }

    [Fact]
    public async Task A_discount_lowers_the_charge()
    {
        await new SetManualDiscountCommandHandler(_orders, _discounts, _user).Handle(new SetManualDiscountCommand(10, DiscountType.FixedAmount, 5m), default);
        Assert.Equal((20m, 2m), (_order.TotalAmount, _order.ServiceChargeAmount));
    }

    [Fact]
    public void Orders_from_before_and_sums_typed_by_hand_are_left_alone()
    {
        var old = new Order { TotalAmount = 25m, Lines = { Line(1, 2, 10m), Line(2, 1, 5m) } };
        var manual = new Order { TotalAmount = 25m, ServiceChargeAmount = 4m, Lines = { Line(1, 2, 10m), Line(2, 1, 5m) } };

        Assert.False(OrderTotalsRepair.Apply(new[] { old, manual }));
        Assert.Null(old.ServiceChargeAmount);
        Assert.Equal(4m, manual.ServiceChargeAmount);
    }

    // ---- changed on the order ----

    private Task<decimal> Set(decimal amount, decimal? percent = null) =>
        new SetOrderServiceChargeCommandHandler(_orders, _user).Handle(new SetOrderServiceChargeCommand(10, amount, percent), default);

    [Fact]
    public async Task A_typed_sum_replaces_the_percentage_and_zero_waives_the_charge()
    {
        await Set(4m);
        OrderTotals.Apply(_order, 100m);
        Assert.Equal((null, 4m), (_order.ServiceChargePercent, _order.ServiceChargeAmount));

        await Set(0m);
        OrderTotals.Apply(_order, 100m);
        Assert.Null(_order.ServiceChargeAmount);
    }

    [Fact]
    public async Task A_typed_percentage_follows_the_bill()
    {
        Assert.Equal(5m, await Set(0m, 20m));
        OrderTotals.Apply(_order, 100m);
        Assert.Equal(20m, _order.ServiceChargeAmount);
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void The_percentage_is_between_0_and_100(int percent, bool valid)
    {
        Assert.Equal(valid, new SetOrderServiceChargeCommandValidator().Validate(new SetOrderServiceChargeCommand(10, 0, percent)).IsValid);
        Assert.Equal(valid, new UpdateCompanySettingsCommandValidator()
            .Validate(new UpdateCompanySettingsCommand(new UpdateCompanySettingsRequest { ServiceChargePercent = percent }, null)).IsValid);
    }

    // ---- paying ----

    [Fact]
    public async Task Paying_at_once_puts_the_charge_in_the_total_only_once()
    {
        _order.DiscountAmount = 5m;
        _order.TableRentalAmount = 3m;   // the rental is not charged for

        var r = await PayAll(25m);   // 25 - 5 + 2 + 3

        Assert.Equal((25m, 2m, 0m), (_order.TotalAmount, _order.ServiceChargeAmount, _order.ChangeAmount));
        Assert.Equal(25m, r.GrandTotal);   // paid: already inside the total
        Assert.False(OrderTotalsRepair.Apply(new[] { _order }));
    }

    [Fact]
    public async Task Paid_in_parts_the_charge_is_taken_once_with_the_last_one()
    {
        var first = await Service().PayAsync(_order, null, 10m, PaymentMethod.Cash, 10m, false, null, default);
        Assert.False(first.OrderClosed);
        Assert.Null(first.Payment.ServiceChargeAmount);

        // Something more is ordered between the two payments: the charge is on the whole bill.
        _order.Lines.Add(Line(3, 1, 15m));
        var last = await Service().PayAsync(_order, null, null, PaymentMethod.Cash, 34m, false, null, default);

        Assert.True(last.OrderClosed);
        Assert.Equal((30m, 4m), (last.Payment.Amount, last.Payment.ServiceChargeAmount));
        Assert.Equal((44m, 4m), (_order.TotalAmount, _order.ServiceChargeAmount));
        Assert.Equal(_order.TotalAmount, _paid.Sum(p => p.Amount + (p.ServiceChargeAmount ?? 0)));
    }

    [Fact]
    public async Task Correcting_a_paid_receipt_moves_the_charge_of_its_payment_too()
    {
        await Service().PayAsync(_order, null, null, PaymentMethod.Cash, 27.5m, false, null, default);

        ReceiptEditor.ApplyLineQuantity(_order, _plov, 1, _paid);

        Assert.Equal((16.5m, 1.5m), (_order.TotalAmount, _order.ServiceChargeAmount));
        Assert.Equal((15m, 1.5m), (_paid[0].Amount, _paid[0].ServiceChargeAmount));
        Assert.Equal(11m, _paid[0].ChangeAmount);
    }
}
