using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Orders.Commands.SetServiceCharge;
using Application.SaleReturn;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using Xunit;

namespace Tests;

public class SaleReturnTests
{
    private readonly ISaleReturnRepository _returns = Substitute.For<ISaleReturnRepository>();
    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();
    private readonly ICashMovementRepository _cash = Substitute.For<ICashMovementRepository>();
    private readonly IRecipeStockDeductionService _stock = Substitute.For<IRecipeStockDeductionService>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public SaleReturnTests()
    {
        _user.CompanyId.Returns(1);
        _user.UserId.Returns(5);
    }

    /// <summary>Line 1: 3 x 10 = 30; line 2: 1 x 20 = 20; a 5 discount leaves 90% of the subtotal paid.</summary>
    private Order PaidOrder(PaymentMethod method = PaymentMethod.Cash, decimal discount = 5)
    {
        var order = new Order { Id = 10, CompanyId = 1, RestaurantId = 2, Status = OrderStatus.Paid, PaymentMethod = method, DiscountAmount = discount, OrderNumber = "N1" };
        order.Lines.Add(new OrderLine { Id = 1, OrderId = 10, MenuItemId = 100, Quantity = 3, UnitPrice = 10, LineTotal = 30, MenuItem = new MenuItem { Name = "Plov" } });
        order.Lines.Add(new OrderLine { Id = 2, OrderId = 10, MenuItemId = 101, Quantity = 1, UnitPrice = 20, LineTotal = 20, MenuItem = new MenuItem { Name = "Tea" } });
        _orders.GetByIdAsync(10, 1, Arg.Any<CancellationToken>()).Returns(order);
        return order;
    }

    private Task<SaleReturnResponse> Return(bool restock = true, string? reason = null, params (int line, int qty)[] lines)
        => new CreateSaleReturnCommandHandler(_returns, _orders, _cash, _stock, _user).Handle(
            new CreateSaleReturnCommand(new CreateSaleReturnRequest
            {
                OrderId = 10, RestockItems = restock, Reason = reason,
                Lines = lines.Select(l => new CreateSaleReturnLineRequest { OrderLineId = l.line, Quantity = l.qty }).ToList()
            }), default);

    [Fact]
    public async Task A_partial_return_refunds_the_paid_share_of_the_unit_price()
    {
        PaidOrder();
        var r = await Return(lines: (1, 1));
        Assert.Equal(9m, r.TotalAmount);   // 10 x 0.9
    }

    [Fact]
    public async Task The_last_return_of_a_line_takes_what_is_left_so_no_cents_remain()
    {
        var order = PaidOrder(discount: 1);   // factor 0.98: 10 -> 9.80 a piece, 30 -> 29.40
        var first = await Return(lines: (1, 1));
        var rest = await Return(lines: (1, 2));

        Assert.Equal(9.8m, first.TotalAmount);
        Assert.Equal(19.6m, rest.TotalAmount);
        Assert.Equal(29.4m, first.TotalAmount + rest.TotalAmount);
        Assert.Equal(3, order.Lines.First().ReturnedQuantity);
    }

    [Fact]
    public async Task A_cash_sale_is_refunded_out_of_the_drawer()
    {
        PaidOrder();
        var r = await Return(reason: " səhv ", lines: [(1, 3), (2, 1)]);

        Assert.Equal(45m, r.TotalAmount);
        await _cash.Received(1).AddAsync(
            Arg.Is<CashMovement>(m => m.Type == CashMovementType.Withdrawal && m.Amount == 45m && m.RestaurantId == 2 && m.CompanyId == 1),
            Arg.Any<CancellationToken>());
        await _returns.Received(1).AddAsync(Arg.Is<Domain.Entities.SaleReturn>(s => s.Reason == "səhv" && s.TotalAmount == 45m), Arg.Any<CancellationToken>());
        await _returns.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_card_sale_does_not_touch_the_drawer()
    {
        PaidOrder(PaymentMethod.Card);
        await Return(lines: (1, 1));
        await _cash.DidNotReceive().AddAsync(Arg.Any<CashMovement>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_credit_sale_lowers_the_customers_debt()
    {
        var order = PaidOrder(PaymentMethod.Credit);
        order.Counterparty = new Counterparty { Id = 3, CurrentDebtAmount = 100 };

        await Return(lines: (1, 1));

        Assert.Equal(91m, order.Counterparty.CurrentDebtAmount);
        await _cash.DidNotReceive().AddAsync(Arg.Any<CashMovement>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Stock_goes_back_only_when_the_goods_are_restocked()
    {
        PaidOrder();
        await Return(restock: true, lines: (1, 2));
        await _stock.Received(1).RestoreForReturnAsync(Arg.Any<Order>(), Arg.Is<OrderLine>(l => l.Id == 1), 2, Arg.Any<string>(), Arg.Any<CancellationToken>());

        _stock.ClearReceivedCalls();
        await Return(restock: false, lines: (2, 1));
        await _stock.DidNotReceive().RestoreForReturnAsync(Arg.Any<Order>(), Arg.Any<OrderLine>(), Arg.Any<int>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Nothing_selected_or_the_same_line_twice_is_refused()
    {
        PaidOrder();
        await Assert.ThrowsAsync<BadRequestException>(() => Return());
        await Assert.ThrowsAsync<BadRequestException>(() => Return(lines: (1, 0)));
        await Assert.ThrowsAsync<BadRequestException>(() => Return(lines: [(1, 1), (1, 1)]));
    }

    [Fact]
    public async Task More_than_what_is_left_or_a_foreign_line_is_refused_without_changes()
    {
        var order = PaidOrder();
        await Assert.ThrowsAsync<BadRequestException>(() => Return(lines: (1, 4)));
        await Assert.ThrowsAsync<BadRequestException>(() => Return(lines: (99, 1)));
        Assert.All(order.Lines, l => Assert.Equal(0, l.ReturnedQuantity));
        await _returns.DidNotReceive().AddAsync(Arg.Any<Domain.Entities.SaleReturn>(), Arg.Any<CancellationToken>());

        await Return(lines: (1, 3));
        await Assert.ThrowsAsync<BadRequestException>(() => Return(lines: (1, 1)));   // already fully returned
    }

    [Fact]
    public async Task Only_a_paid_sale_of_the_callers_company_can_be_returned()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Return(lines: (1, 1)));   // not found at all

        var open = PaidOrder();
        open.Status = OrderStatus.Open;
        await Assert.ThrowsAsync<NotFoundException>(() => Return(lines: (1, 1)));

        open.Status = OrderStatus.Paid;
        open.PaymentMethod = null;
        await Assert.ThrowsAsync<NotFoundException>(() => Return(lines: (1, 1)));
    }

    [Fact]
    public async Task Cancelled_lines_cannot_be_returned()
    {
        var order = PaidOrder();
        order.Lines.First(l => l.Id == 2).Status = OrderLineStatus.Cancelled;
        await Assert.ThrowsAsync<BadRequestException>(() => Return(lines: (2, 1)));
    }

    // ---- service charge ----

    private SetOrderServiceChargeCommandHandler Charger() => new(_orders, _user);

    [Fact]
    public async Task The_service_charge_is_rounded_and_zero_clears_it()
    {
        var order = new Order { Id = 10, CompanyId = 1, Status = OrderStatus.Open };
        _orders.GetByIdAsync(10, 1, Arg.Any<CancellationToken>()).Returns(order);

        Assert.Equal(2.35m, await Charger().Handle(new SetOrderServiceChargeCommand(10, 2.345m), default));
        Assert.Equal(2.35m, order.ServiceChargeAmount);

        await Charger().Handle(new SetOrderServiceChargeCommand(10, 0), default);
        Assert.Null(order.ServiceChargeAmount);
        await Charger().Handle(new SetOrderServiceChargeCommand(10, -4), default);
        Assert.Null(order.ServiceChargeAmount);
    }

    [Fact]
    public async Task A_service_charge_cannot_go_on_a_paid_cancelled_or_locked_order()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Charger().Handle(new SetOrderServiceChargeCommand(10, 1), default));

        var order = new Order { Id = 10, CompanyId = 1, Status = OrderStatus.Paid };
        _orders.GetByIdAsync(10, 1, Arg.Any<CancellationToken>()).Returns(order);
        await Assert.ThrowsAsync<BadRequestException>(() => Charger().Handle(new SetOrderServiceChargeCommand(10, 1), default));

        order.Status = OrderStatus.Cancelled;
        await Assert.ThrowsAsync<BadRequestException>(() => Charger().Handle(new SetOrderServiceChargeCommand(10, 1), default));

        order.Status = OrderStatus.Open;
        order.IsBillLocked = true;
        await Assert.ThrowsAsync<BadRequestException>(() => Charger().Handle(new SetOrderServiceChargeCommand(10, 1), default));
    }
}
