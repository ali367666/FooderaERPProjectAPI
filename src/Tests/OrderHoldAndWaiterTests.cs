using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.OrderLines.Commands.SetHold;
using Application.Orders.Commands.ReassignWaiter;
using Application.Orders.Commands.SetOrderHold;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using Xunit;

namespace Tests;

public class OrderHoldAndWaiterTests
{
    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();
    private readonly IOrderLineRepository _lines = Substitute.For<IOrderLineRepository>();
    private readonly IEmployeeRepository _employees = Substitute.For<IEmployeeRepository>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly Order _order;
    private readonly OrderLine _line;

    public OrderHoldAndWaiterTests()
    {
        _user.CompanyId.Returns(1);
        var menu = new MenuItem { Id = 100, Name = "Plov", UnitId = 1 };
        _line = new OrderLine { Id = 1, OrderId = 10, MenuItemId = 100, MenuItem = menu, Quantity = 1 };
        _order = new Order { Id = 10, CompanyId = 1, Status = OrderStatus.Open, WaiterId = 7 };
        _order.Lines.Add(_line);
        _orders.GetByIdAsync(10, 1, Arg.Any<CancellationToken>()).Returns(_order);
        _lines.GetByIdAsync(1, 1, Arg.Any<CancellationToken>()).Returns(_line);
        _employees.GetByIdAsync(8, 1, Arg.Any<CancellationToken>()).Returns(new Employee { Id = 8, FirstName = "Ali", LastName = "V" });
    }

    // ---- hold whole order ----

    private Task<Application.Orders.Dtos.OrderResponse> Hold(int id, bool hold)
        => new SetOrderHoldCommandHandler(_orders, _user).Handle(new SetOrderHoldCommand(id, hold), default);

    [Fact]
    public async Task An_order_can_be_parked_and_released()
    {
        Assert.NotNull((await Hold(10, true)).HoldUntilUtc);
        Assert.NotNull(_order.HoldUntilUtc);

        Assert.Null((await Hold(10, false)).HoldUntilUtc);
        Assert.Null(_order.HoldUntilUtc);
    }

    [Theory]
    [InlineData(OrderStatus.Paid)]
    [InlineData(OrderStatus.Cancelled)]
    public async Task A_closed_order_cannot_be_parked(OrderStatus status)
    {
        _order.Status = status;
        await Assert.ThrowsAnyAsync<Exception>(() => Hold(10, true));
        Assert.Null(_order.HoldUntilUtc);
    }

    [Fact]
    public async Task Parking_a_missing_order_fails()
    {
        var ex = await Assert.ThrowsAnyAsync<Exception>(() => Hold(99, true));
        Assert.Equal("Sifariş tapılmadı.", ex.Message);
    }

    // ---- hold one line ----

    private Task<Application.Orders.Dtos.OrderResponse> HoldLine(int id, int? minutes)
        => new SetOrderLineHoldCommandHandler(_lines, _orders, _user).Handle(new SetOrderLineHoldCommand(id, minutes), default);

    [Fact]
    public async Task A_line_is_held_for_the_given_minutes_and_released_with_none_or_zero()
    {
        await HoldLine(1, 10);
        Assert.InRange(_line.HoldUntilUtc!.Value, DateTime.UtcNow.AddMinutes(9), DateTime.UtcNow.AddMinutes(11));

        await HoldLine(1, 0);
        Assert.Null(_line.HoldUntilUtc);

        await HoldLine(1, 5);
        await HoldLine(1, null);
        Assert.Null(_line.HoldUntilUtc);
    }

    [Fact]
    public async Task A_line_of_a_closed_order_or_a_missing_line_cannot_be_held()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => HoldLine(99, 5));

        _order.Status = OrderStatus.Paid;
        await Assert.ThrowsAnyAsync<Exception>(() => HoldLine(1, 5));
        Assert.Null(_line.HoldUntilUtc);
    }

    // ---- reassign waiter ----

    private Task<Application.Orders.Dtos.OrderResponse> Reassign(int orderId, int employeeId)
        => new ReassignOrderWaiterCommandHandler(_orders, _employees, _user, _audit)
            .Handle(new ReassignOrderWaiterCommand(orderId, employeeId), default);

    [Fact]
    public async Task The_waiter_of_an_open_order_can_be_changed_and_the_change_is_audited()
    {
        var r = await Reassign(10, 8);

        Assert.Equal(8, _order.WaiterId);
        Assert.Equal(8, r.WaiterId);
        await _audit.Received(1).LogAsync(Arg.Is<AuditLogEntry>(a => a.ActionType == "ReassignWaiter" && a.EntityId == "10"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_failing_audit_does_not_block_the_reassignment()
    {
        _audit.LogAsync(Arg.Any<AuditLogEntry>(), Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new Exception("down"));

        await Reassign(10, 8);

        Assert.Equal(8, _order.WaiterId);
    }

    [Fact]
    public async Task Reassigning_needs_an_open_order_and_an_employee_of_the_company()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => Reassign(99, 8));
        await Assert.ThrowsAnyAsync<Exception>(() => Reassign(10, 99));
        Assert.Equal(7, _order.WaiterId);

        _order.Status = OrderStatus.Paid;
        await Assert.ThrowsAnyAsync<Exception>(() => Reassign(10, 8));
        Assert.Equal(7, _order.WaiterId);
        await _orders.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
