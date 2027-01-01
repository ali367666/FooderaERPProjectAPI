using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.OrderLines.Commands.Delete;
using Application.Orders.Commands.Delete;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

public class DeleteOrderTests
{
    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();
    private readonly IOrderLineRepository _lines = Substitute.For<IOrderLineRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IOrderCancellationRepository _cancellations = Substitute.For<IOrderCancellationRepository>();
    private readonly IRecipeStockDeductionService _stock = Substitute.For<IRecipeStockDeductionService>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();

    public DeleteOrderTests()
    {
        _user.CompanyId.Returns(1);
        _user.UserId.Returns(5);
        _user.HasPermission(Domain.Constants.AppPermissions.PosDeleteProductInSale).Returns(true);
    }

    private static OrderLine Line(int id, decimal total, OrderLineStatus status = OrderLineStatus.Pending, DateTime? kitchenAt = null, int? parent = null)
        => new() { Id = id, OrderId = 10, Quantity = 1, UnitPrice = total, LineTotal = total, Status = status, KitchenPrintedAt = kitchenAt, ParentLineId = parent, MenuItem = new MenuItem { Name = "Item" + id } };

    private Order Order(OrderStatus status, params OrderLine[] lines)
    {
        var order = new Order { Id = 10, CompanyId = 1, Status = status, TotalAmount = lines.Sum(l => l.LineTotal) };
        foreach (var l in lines) order.Lines.Add(l);
        _orders.GetByIdAsync(10, 1, Arg.Any<CancellationToken>()).Returns(order);
        return order;
    }

    private DeleteOrderCommandHandler OrderDeleter()
        => new(_orders, _user, _audit, _cancellations, _stock, NullLogger<DeleteOrderCommandHandler>.Instance);

    private DeleteOrderLineCommandHandler LineDeleter()
        => new(_lines, _orders, _stock, _user, _audit, _cancellations, NullLogger<DeleteOrderLineCommandHandler>.Instance,
            KitchenOn());

    private static ICompanySettingsRepository KitchenOn()
    {
        var settings = Substitute.For<ICompanySettingsRepository>();
        settings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new CompanySettings { KitchenApprovalRequired = true });
        return settings;
    }

    // ---- whole order ----

    [Theory]
    [InlineData(OrderStatus.Draft, true)]
    [InlineData(OrderStatus.Open, true)]
    [InlineData(OrderStatus.Cancelled, true)]
    [InlineData(OrderStatus.InPreparation, false)]
    [InlineData(OrderStatus.Served, false)]
    public async Task Stock_is_returned_only_while_the_food_was_not_made(OrderStatus status, bool restored)
    {
        var order = Order(status, Line(1, 5), Line(2, 3));

        await OrderDeleter().Handle(new DeleteOrderCommand(10, "Səhv"), default);

        _orders.Received(1).Delete(order);
        await _stock.Received(restored ? 2 : 0).RestoreForOrderLineAsync(Arg.Any<OrderLine>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_deleted_receipt_is_kept_in_the_cancellations_with_a_default_reason()
    {
        Order(OrderStatus.Open, Line(1, 5));

        await OrderDeleter().Handle(new DeleteOrderCommand(10), default);

        await _cancellations.Received(1).AddAsync(
            Arg.Is<OrderCancellation>(c => c.OrderId == 10 && c.Reason == "Çek silindi"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_already_cancelled_order_is_not_logged_twice()
    {
        Order(OrderStatus.Cancelled, Line(1, 5));
        await OrderDeleter().Handle(new DeleteOrderCommand(10), default);
        await _cancellations.DidNotReceive().AddAsync(Arg.Any<OrderCancellation>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_missing_order_or_one_with_a_locked_bill_cannot_be_deleted()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => OrderDeleter().Handle(new DeleteOrderCommand(99), default));

        var locked = Order(OrderStatus.Open, Line(1, 5));
        locked.IsBillLocked = true;
        await Assert.ThrowsAsync<BadRequestException>(() => OrderDeleter().Handle(new DeleteOrderCommand(10), default));
        _orders.DidNotReceive().Delete(Arg.Any<Order>());
    }

    // ---- one line ----

    private void Existing(OrderLine line) => _lines.GetByIdAsync(line.Id, 1, Arg.Any<CancellationToken>()).Returns(line);

    [Fact]
    public async Task A_line_removed_before_the_kitchen_needs_no_reason_and_lowers_the_total()
    {
        var a = Line(1, 5); var b = Line(2, 3);
        var order = Order(OrderStatus.Open, a, b);
        Existing(a);

        var r = await LineDeleter().Handle(new DeleteOrderLineCommand(1), default);

        Assert.Equal(3, order.TotalAmount);
        _lines.Received(1).Delete(a);
        await _stock.Received(1).RestoreForOrderLineAsync(a, Arg.Any<CancellationToken>());
        await _cancellations.Received(1).AddAsync(
            Arg.Is<OrderCancellation>(c => c.Reason == "Göndərilmədən silindi"), Arg.Any<CancellationToken>());
        Assert.Equal(10, r.Id);
    }

    [Fact]
    public async Task A_line_already_sent_to_the_kitchen_needs_a_reason()
    {
        var a = Line(1, 5, kitchenAt: DateTime.UtcNow);
        var order = Order(OrderStatus.Open, a);
        Existing(a);

        await Assert.ThrowsAnyAsync<Exception>(() => LineDeleter().Handle(new DeleteOrderLineCommand(1), default));
        Assert.Equal(5, order.TotalAmount);

        await LineDeleter().Handle(new DeleteOrderLineCommand(1, " Müştəri imtina etdi "), default);
        await _cancellations.Received(1).AddAsync(
            Arg.Is<OrderCancellation>(c => c.Reason == "Müştəri imtina etdi"), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(OrderLineStatus.InPreparation)]
    [InlineData(OrderLineStatus.Ready)]
    [InlineData(OrderLineStatus.Served)]
    public async Task A_line_the_kitchen_has_started_cannot_be_removed(OrderLineStatus status)
    {
        var a = Line(1, 5, status, DateTime.UtcNow);
        Order(OrderStatus.Open, a);
        Existing(a);

        await Assert.ThrowsAnyAsync<Exception>(() => LineDeleter().Handle(new DeleteOrderLineCommand(1, "x"), default));
        _lines.DidNotReceive().Delete(Arg.Any<OrderLine>());
    }

    [Theory]
    [InlineData(OrderStatus.Paid)]
    [InlineData(OrderStatus.Cancelled)]
    public async Task Lines_of_a_paid_or_cancelled_order_cannot_be_removed(OrderStatus status)
    {
        var a = Line(1, 5);
        Order(status, a);
        Existing(a);
        await Assert.ThrowsAnyAsync<Exception>(() => LineDeleter().Handle(new DeleteOrderLineCommand(1), default));
    }

    [Fact]
    public async Task A_locked_bill_or_a_missing_line_is_refused()
    {
        var a = Line(1, 5);
        Order(OrderStatus.Open, a).IsBillLocked = true;
        Existing(a);
        await Assert.ThrowsAsync<BadRequestException>(() => LineDeleter().Handle(new DeleteOrderLineCommand(1), default));
        await Assert.ThrowsAnyAsync<Exception>(() => LineDeleter().Handle(new DeleteOrderLineCommand(99), default));
    }

    [Fact]
    public async Task Removing_a_cancelled_line_does_not_lower_the_total_again()
    {
        var a = Line(1, 5, OrderLineStatus.Cancelled); var b = Line(2, 3);
        var order = Order(OrderStatus.Open, a, b);
        order.TotalAmount = 3;   // the cancelled line was already taken off
        Existing(a);

        await LineDeleter().Handle(new DeleteOrderLineCommand(1), default);

        Assert.Equal(3, order.TotalAmount);
    }

    [Fact]
    public async Task Removing_a_line_removes_its_child_lines_and_returns_their_stock()
    {
        var parent = Line(1, 5); var child = Line(2, 0, parent: 1);
        var order = Order(OrderStatus.Open, parent, child);
        Existing(parent);

        await LineDeleter().Handle(new DeleteOrderLineCommand(1), default);

        _lines.Received(1).Delete(child);
        Assert.DoesNotContain(child, order.Lines);
        await _stock.Received(1).RestoreForOrderLineAsync(child, Arg.Any<CancellationToken>());
        await _stock.Received(1).RestoreForOrderLineAsync(parent, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_total_never_goes_below_zero()
    {
        var a = Line(1, 5);
        var order = Order(OrderStatus.Open, a);
        order.TotalAmount = 2;
        Existing(a);

        await LineDeleter().Handle(new DeleteOrderLineCommand(1), default);

        Assert.Equal(0, order.TotalAmount);
    }
}
