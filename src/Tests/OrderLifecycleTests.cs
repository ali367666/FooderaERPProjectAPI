using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Orders.Commands.Start;
using Application.Orders.Commands.Submit;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using Xunit;

namespace Tests;

public class OrderLifecycleTests
{
    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();
    private readonly IMenuItemSetComponentRepository _components = Substitute.For<IMenuItemSetComponentRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly Order _order;

    public OrderLifecycleTests()
    {
        _user.CompanyId.Returns(1);
        _user.UserId.Returns(5);
        _order = new Order { Id = 10, CompanyId = 1, Status = OrderStatus.Draft };
        _order.Lines.Add(new OrderLine { Id = 1, OrderId = 10, MenuItemId = 100, MenuItem = new MenuItem { Id = 100, Name = "Plov", UnitId = 1 }, Quantity = 2, UnitPrice = 10, LineTotal = 20 });
        _orders.GetByIdAsync(10, 1, Arg.Any<CancellationToken>()).Returns(_order);
    }

    private Task<Application.Orders.Dtos.OrderResponse> Submit(int id = 10)
        => new SubmitOrderCommandHandler(_orders, _components, _user).Handle(new SubmitOrderCommand(id), default);

    private Task<Application.Orders.Dtos.OrderResponse> Start(int id = 10)
        => new StartOrderCommandHandler(_orders, _user).Handle(new StartOrderCommand(id), default);

    // ---- submit ----

    [Fact]
    public async Task A_draft_with_lines_is_submitted_and_becomes_open()
    {
        var r = await Submit();

        Assert.Equal(OrderStatus.Open, _order.Status);
        Assert.Equal("Open", r.Status);
        Assert.Equal(20, r.TotalAmount);
    }

    [Fact]
    public async Task An_empty_draft_a_non_draft_or_a_missing_order_cannot_be_submitted()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => Submit(99));

        _order.Status = OrderStatus.Open;
        await Assert.ThrowsAnyAsync<Exception>(() => Submit());

        _order.Status = OrderStatus.Draft;
        _order.Lines.Clear();
        await Assert.ThrowsAnyAsync<Exception>(() => Submit());
        Assert.Equal(OrderStatus.Draft, _order.Status);
        await _orders.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- start ----

    [Fact]
    public async Task Starting_an_open_order_marks_it_in_preparation_by_the_caller()
    {
        _order.Status = OrderStatus.Open;

        var r = await Start();

        Assert.Equal(OrderStatus.InPreparation, _order.Status);
        Assert.Equal(5, _order.ProcessedByUserId);
        Assert.NotNull(_order.ProcessedAt);
        Assert.Equal(5, r.ProcessedByUserId);
    }

    [Fact]
    public async Task Starting_fails_for_an_anonymous_caller_a_wrong_status_or_an_order_taken_by_someone_else()
    {
        _order.Status = OrderStatus.Open;

        _order.ProcessedByUserId = 6;
        await Assert.ThrowsAnyAsync<Exception>(() => Start());

        _order.ProcessedByUserId = null;
        _order.Status = OrderStatus.Draft;
        await Assert.ThrowsAnyAsync<Exception>(() => Start());

        _order.Status = OrderStatus.Open;
        await Assert.ThrowsAnyAsync<Exception>(() => Start(99));

        _user.UserId.Returns(0);
        await Assert.ThrowsAnyAsync<Exception>(() => Start());
        Assert.Equal(OrderStatus.Open, _order.Status);
    }

    [Fact]
    public async Task The_same_user_may_restart_an_order_they_already_own()
    {
        _order.Status = OrderStatus.Open;
        _order.ProcessedByUserId = 5;

        await Start();

        Assert.Equal(OrderStatus.InPreparation, _order.Status);
    }
}
