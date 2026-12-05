using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Kitchen.Commands.MarkReady;
using Application.Kitchen.Commands.StartPreparation;
using Application.OrderLines.Commands.MarkServed;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Persistence.Repositories;
using Xunit;

namespace Tests;

/// <summary>
/// A kitchen line goes Pending -> InPreparation -> Ready -> Served, and the order above it follows. Real repositories on the InMemory
/// database; the stock deduction and the audit log are watched.
/// </summary>
public class KitchenFlowTests
{
    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IRecipeStockDeductionService _deduction = Substitute.For<IRecipeStockDeductionService>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();

    public KitchenFlowTests()
    {
        _user.CompanyId.Returns(1);
        _db.MenuItems.Add(new MenuItem { Id = 1, CompanyId = 1, Name = "Plov" });
        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = 1, Name = "Mərkəz" });
        _db.RestaurantTables.Add(new RestaurantTable { Id = 1, CompanyId = 1, RestaurantId = 1, Name = "Masa 1", Capacity = 4 });
        _db.Employees.Add(new Employee { Id = 1, CompanyId = 1, FirstName = "Aygün", LastName = "Əliyeva" });
        _db.SaveChanges();
    }

    private void Seed(params (int Id, OrderLineStatus Status, PreparationType Type)[] lines)
    {
        var order = new Order { Id = 1, CompanyId = 1, OrderNumber = "O-1", Status = OrderStatus.Open, RestaurantId = 1, TableId = 1, WaiterId = 1 };
        foreach (var l in lines)
            order.Lines.Add(new OrderLine { Id = l.Id, CompanyId = 1, MenuItemId = 1, Quantity = 1, Status = l.Status, PreparationType = l.Type });
        _db.Orders.Add(order);
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
    }

    private Task Start(int lineId) =>
        new StartKitchenOrderLineCommandHandler(new OrderLineRepository(_db), new OrderRepository(_db), _user)
            .Handle(new StartKitchenOrderLineCommand(lineId), default);

    private Task Ready(int lineId) =>
        new MarkKitchenOrderLineReadyCommandHandler(new OrderLineRepository(_db), new OrderRepository(_db), _deduction, _user, _audit,
            NullLogger<MarkKitchenOrderLineReadyCommandHandler>.Instance).Handle(new MarkKitchenOrderLineReadyCommand(lineId), default);

    private Task Serve(int lineId) =>
        new MarkOrderLineServedCommandHandler(new OrderLineRepository(_db), new OrderRepository(_db), _user, _audit,
            NullLogger<MarkOrderLineServedCommandHandler>.Instance).Handle(new MarkOrderLineServedCommand(lineId), default);

    private OrderLine Line(int id) => _db.OrderLines.AsNoTracking().Single(x => x.Id == id);
    private OrderStatus OrderState() => _db.Orders.AsNoTracking().Single().Status;

    // ---- accepting a line ----

    [Fact]
    public async Task Accepting_a_pending_kitchen_line_starts_it_and_puts_the_order_in_preparation()
    {
        Seed((1, OrderLineStatus.Pending, PreparationType.Kitchen));

        await Start(1);

        Assert.Equal(OrderLineStatus.InPreparation, Line(1).Status);
        Assert.NotNull(Line(1).KitchenStartedAtUtc);
        Assert.Equal(OrderStatus.InPreparation, OrderState());
    }

    [Fact]
    public async Task Only_a_pending_kitchen_line_can_be_accepted()
    {
        Seed((1, OrderLineStatus.InPreparation, PreparationType.Kitchen), (2, OrderLineStatus.Pending, PreparationType.Bar), (3, OrderLineStatus.Ready, PreparationType.Kitchen));

        await Assert.ThrowsAsync<BadRequestException>(() => Start(1));
        await Assert.ThrowsAsync<BadRequestException>(() => Start(2));
        await Assert.ThrowsAsync<BadRequestException>(() => Start(3));
        await Assert.ThrowsAsync<NotFoundException>(() => Start(99));
        Assert.Equal(OrderStatus.Open, OrderState());
    }

    [Fact]
    public async Task A_line_of_another_company_cannot_be_accepted()
    {
        Seed((1, OrderLineStatus.Pending, PreparationType.Kitchen));
        _user.CompanyId.Returns(2);

        await Assert.ThrowsAsync<NotFoundException>(() => Start(1));
        Assert.Equal(OrderLineStatus.Pending, Line(1).Status);
    }

    // ---- marking ready ----

    [Fact]
    public async Task A_ready_line_deducts_the_recipe_stock_once_and_is_audited()
    {
        Seed((1, OrderLineStatus.InPreparation, PreparationType.Kitchen), (2, OrderLineStatus.InPreparation, PreparationType.Kitchen));

        await Ready(1);

        Assert.Equal(OrderLineStatus.Ready, Line(1).Status);
        Assert.NotNull(Line(1).KitchenReadyAtUtc);
        await _deduction.Received(1).DeductForOrderLineAsync(Arg.Is<OrderLine>(l => l.Id == 1), Arg.Any<CancellationToken>());
        await _audit.Received().LogAsync(Arg.Is<AuditLogEntry>(e => e.EntityName == "OrderLine" && e.ActionType == "MarkReady"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Stock_already_taken_is_not_taken_again()
    {
        Seed((1, OrderLineStatus.InPreparation, PreparationType.Kitchen));
        _db.OrderLines.Single().IsStockDeducted = true;
        _db.SaveChanges();
        _db.ChangeTracker.Clear();

        await Ready(1);

        await _deduction.DidNotReceive().DeductForOrderLineAsync(Arg.Any<OrderLine>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_order_is_ready_only_when_every_kitchen_line_is()
    {
        Seed((1, OrderLineStatus.InPreparation, PreparationType.Kitchen), (2, OrderLineStatus.InPreparation, PreparationType.Kitchen));

        await Ready(1);
        Assert.Equal(OrderStatus.InPreparation, OrderState());

        _db.ChangeTracker.Clear();
        await Ready(2);
        Assert.Equal(OrderStatus.Ready, OrderState());
    }

    [Fact]
    public async Task Cancelled_kitchen_lines_and_bar_lines_do_not_hold_the_order_back()
    {
        Seed((1, OrderLineStatus.InPreparation, PreparationType.Kitchen), (2, OrderLineStatus.Cancelled, PreparationType.Kitchen), (3, OrderLineStatus.Pending, PreparationType.Bar));

        await Ready(1);

        Assert.Equal(OrderStatus.Ready, OrderState());
    }

    [Fact]
    public async Task Only_an_accepted_kitchen_line_can_be_marked_ready()
    {
        Seed((1, OrderLineStatus.Pending, PreparationType.Kitchen), (2, OrderLineStatus.InPreparation, PreparationType.Bar));

        await Assert.ThrowsAsync<BadRequestException>(() => Ready(1));
        await Assert.ThrowsAsync<BadRequestException>(() => Ready(2));
        await Assert.ThrowsAsync<NotFoundException>(() => Ready(99));
        await _deduction.DidNotReceive().DeductForOrderLineAsync(Arg.Any<OrderLine>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_failing_audit_log_does_not_undo_the_ready_line()
    {
        Seed((1, OrderLineStatus.InPreparation, PreparationType.Kitchen));
        _audit.LogAsync(Arg.Any<AuditLogEntry>(), Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new InvalidOperationException("log down"));

        await Ready(1);

        Assert.Equal(OrderLineStatus.Ready, Line(1).Status);
    }

    // ---- serving ----

    [Fact]
    public async Task Serving_every_active_line_serves_the_order()
    {
        Seed((1, OrderLineStatus.Ready, PreparationType.Kitchen), (2, OrderLineStatus.Served, PreparationType.Bar), (3, OrderLineStatus.Cancelled, PreparationType.Kitchen));

        await Serve(1);

        Assert.Equal(OrderLineStatus.Served, Line(1).Status);
        Assert.Equal(OrderStatus.Served, OrderState());
    }

    [Fact]
    public async Task While_another_line_is_still_cooking_the_order_is_in_preparation()
    {
        Seed((1, OrderLineStatus.Ready, PreparationType.Kitchen), (2, OrderLineStatus.InPreparation, PreparationType.Kitchen));

        await Serve(1);

        Assert.Equal(OrderStatus.InPreparation, OrderState());
    }

    [Fact]
    public async Task When_the_rest_is_ready_but_not_served_the_order_is_ready()
    {
        Seed((1, OrderLineStatus.Ready, PreparationType.Kitchen), (2, OrderLineStatus.Ready, PreparationType.Kitchen));

        await Serve(1);

        Assert.Equal(OrderStatus.Ready, OrderState());
    }

    [Fact]
    public async Task Only_a_ready_line_can_be_served()
    {
        Seed((1, OrderLineStatus.Pending, PreparationType.Kitchen), (2, OrderLineStatus.Served, PreparationType.Kitchen));

        await Assert.ThrowsAnyAsync<Exception>(() => Serve(1));
        await Assert.ThrowsAnyAsync<Exception>(() => Serve(2));
        await Assert.ThrowsAnyAsync<Exception>(() => Serve(99));
        Assert.Equal(OrderLineStatus.Pending, Line(1).Status);
    }
}
