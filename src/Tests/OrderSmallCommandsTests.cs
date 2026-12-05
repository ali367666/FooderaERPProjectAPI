using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Orders.Commands.Bill;
using Application.Orders.Commands.DiscardEmpty;
using Application.Orders.Commands.SetCounterparty;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Persistence.Repositories;
using Xunit;
using NewServe = Application.Order.Commands.Serve;
using OldServe = Application.Orders.Commands.Serve;

namespace Tests;

/// <summary>
/// The small order commands: discard an accidental open, print and unlock the bill, pick the customer, serve the order. Real repositories
/// on the InMemory database.
/// </summary>
public class OrderSmallCommandsTests
{
    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public OrderSmallCommandsTests()
    {
        _user.CompanyId.Returns(1);
        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = 1, Name = "Mərkəz" });
        _db.RestaurantTables.Add(new RestaurantTable { Id = 1, CompanyId = 1, RestaurantId = 1, Name = "Masa 1", Capacity = 4 });
        _db.Employees.Add(new Employee { Id = 1, CompanyId = 1, FirstName = "Aygün", LastName = "Əliyeva" });
        _db.MenuItems.Add(new MenuItem { Id = 1, CompanyId = 1, Name = "Plov" });
        _db.CounterpartyCategories.Add(new CounterpartyCategory { Id = 1, CompanyId = 1, Name = "Müştəri" });
        _db.CounterpartyCategories.Add(new CounterpartyCategory { Id = 2, CompanyId = 2, Name = "Müştəri" });
        _db.SaveChanges();
    }

    private void SeedOrder(OrderStatus status, int companyId = 1, params OrderLineStatus[] lines)
    {
        var order = new Order { Id = 1, CompanyId = companyId, OrderNumber = "O-1", RestaurantId = 1, TableId = 1, WaiterId = 1, Status = status };
        var id = 1;
        foreach (var s in lines)
            order.Lines.Add(new OrderLine { Id = id++, CompanyId = companyId, MenuItemId = 1, Quantity = 1, Status = s });
        _db.Orders.Add(order);
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
    }

    private Order Reload() => _db.Orders.AsNoTracking().Single();

    // ---- discarding an accidental open ----

    private Task Discard() => new DiscardEmptyOrderCommandHandler(new OrderRepository(_db), _user).Handle(new DiscardEmptyOrderCommand(1), default);

    [Fact]
    public async Task An_empty_draft_order_is_cancelled_and_closed()
    {
        SeedOrder(OrderStatus.Draft);

        await Discard();

        Assert.Equal(OrderStatus.Cancelled, Reload().Status);
        Assert.NotNull(Reload().ClosedAt);
    }

    [Fact]
    public async Task A_draft_whose_only_lines_are_cancelled_can_still_be_discarded()
    {
        SeedOrder(OrderStatus.Draft, 1, OrderLineStatus.Cancelled, OrderLineStatus.Cancelled);

        await Discard();

        Assert.Equal(OrderStatus.Cancelled, Reload().Status);
    }

    [Theory]
    [InlineData(OrderStatus.Open)]
    [InlineData(OrderStatus.Paid)]
    [InlineData(OrderStatus.InPreparation)]
    public async Task A_started_order_cannot_be_discarded_this_way(OrderStatus status)
    {
        SeedOrder(status);

        await Assert.ThrowsAnyAsync<Exception>(Discard);
        Assert.Equal(status, Reload().Status);
    }

    [Fact]
    public async Task A_draft_with_a_live_line_cannot_be_discarded_and_another_companys_order_is_not_found()
    {
        SeedOrder(OrderStatus.Draft, 1, OrderLineStatus.Pending);
        await Assert.ThrowsAnyAsync<Exception>(Discard);
        Assert.Equal(OrderStatus.Draft, Reload().Status);

        _user.CompanyId.Returns(2);
        await Assert.ThrowsAnyAsync<Exception>(Discard);
    }

    // ---- the bill ----

    private Task<bool> Print(bool final = false, bool lockSetting = false)
    {
        var settings = new CompanySettings { CompanyId = 1, LockOrderAfterBill = lockSetting };
        var settingsRepo = Substitute.For<ICompanySettingsRepository>();
        settingsRepo.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(settings);
        return new MarkBillPrintedCommandHandler(new OrderRepository(_db), settingsRepo, _user).Handle(new MarkBillPrintedCommand(1, final), default);
    }

    [Fact]
    public async Task A_pre_check_print_stamps_the_time_but_leaves_the_order_editable()
    {
        SeedOrder(OrderStatus.Open);

        var locked = await Print(final: false, lockSetting: false);

        Assert.False(locked);
        Assert.NotNull(Reload().BillPrintedAt);
        Assert.False(Reload().IsBillLocked);
    }

    [Fact]
    public async Task The_final_print_or_the_company_setting_locks_the_order()
    {
        SeedOrder(OrderStatus.Open);
        Assert.True(await Print(final: true));
        Assert.True(Reload().IsBillLocked);

        _db.ChangeTracker.Clear();
        _db.Orders.Single().IsBillLocked = false;
        _db.SaveChanges();
        _db.ChangeTracker.Clear();

        Assert.True(await Print(final: false, lockSetting: true));
    }

    [Theory]
    [InlineData(OrderStatus.Paid)]
    [InlineData(OrderStatus.Cancelled)]
    public async Task A_finished_order_is_not_touched_by_a_bill_print(OrderStatus status)
    {
        SeedOrder(status);

        await Print(final: true);

        Assert.Null(Reload().BillPrintedAt);
        Assert.False(Reload().IsBillLocked);
    }

    [Fact]
    public async Task Unlocking_opens_the_order_again_and_unlocking_an_open_one_does_nothing()
    {
        SeedOrder(OrderStatus.Open);
        await Print(final: true);
        _db.ChangeTracker.Clear();
        var unlock = new UnlockBillCommandHandler(new OrderRepository(_db), _user);

        await unlock.Handle(new UnlockBillCommand(1), default);
        Assert.False(Reload().IsBillLocked);

        _db.ChangeTracker.Clear();
        await unlock.Handle(new UnlockBillCommand(1), default);
        Assert.False(Reload().IsBillLocked);
        await Assert.ThrowsAsync<NotFoundException>(() => unlock.Handle(new UnlockBillCommand(99), default));
    }

    // ---- the customer of an order ----

    private Task SetCustomer(int? counterpartyId) =>
        new SetOrderCounterpartyCommandHandler(new OrderRepository(_db), new CounterpartyRepository(_db), _user)
            .Handle(new SetOrderCounterpartyCommand(1, counterpartyId), default);

    [Fact]
    public async Task An_active_customer_is_attached_and_null_detaches_them()
    {
        _db.Counterparties.Add(new Counterparty { Id = 4, CompanyId = 1, CategoryId = 1, Name = "Əli MMC", IsActive = true });
        _db.SaveChanges();
        SeedOrder(OrderStatus.Open);

        await SetCustomer(4);
        Assert.Equal(4, Reload().CounterpartyId);

        _db.ChangeTracker.Clear();
        await SetCustomer(null);
        Assert.Null(Reload().CounterpartyId);
    }

    [Fact]
    public async Task An_inactive_or_foreign_or_missing_customer_is_refused()
    {
        _db.Counterparties.Add(new Counterparty { Id = 4, CompanyId = 1, CategoryId = 1, Name = "Passiv", IsActive = false });
        _db.Counterparties.Add(new Counterparty { Id = 5, CompanyId = 2, CategoryId = 2, Name = "Başqa", IsActive = true });
        _db.SaveChanges();
        SeedOrder(OrderStatus.Open);

        await Assert.ThrowsAsync<BadRequestException>(() => SetCustomer(4));
        await Assert.ThrowsAnyAsync<Exception>(() => SetCustomer(5));
        await Assert.ThrowsAnyAsync<Exception>(() => SetCustomer(99));
        Assert.Null(Reload().CounterpartyId);
    }

    [Theory]
    [InlineData(OrderStatus.Paid)]
    [InlineData(OrderStatus.Cancelled)]
    public async Task The_customer_of_a_finished_order_cannot_be_changed(OrderStatus status)
    {
        _db.Counterparties.Add(new Counterparty { Id = 4, CompanyId = 1, CategoryId = 1, Name = "Əli", IsActive = true });
        _db.SaveChanges();
        SeedOrder(status);

        await Assert.ThrowsAnyAsync<Exception>(() => SetCustomer(4));
        Assert.Null(Reload().CounterpartyId);
    }

    // ---- serving the whole order ----

    [Fact]
    public async Task Serving_a_ready_order_serves_its_ready_lines_only()
    {
        SeedOrder(OrderStatus.Ready, 1, OrderLineStatus.Ready, OrderLineStatus.Cancelled, OrderLineStatus.Served);

        var result = await new NewServe.ServeOrderCommandHandler(new OrderRepository(_db), _user).Handle(new NewServe.ServeOrderCommand(1), default);

        Assert.True(result.Success);
        Assert.Equal(OrderStatus.Served, Reload().Status);
        Assert.Equal(new[] { OrderLineStatus.Served, OrderLineStatus.Cancelled, OrderLineStatus.Served },
            _db.OrderLines.AsNoTracking().OrderBy(x => x.Id).Select(x => x.Status).ToArray());
    }

    [Theory]
    [InlineData(OrderStatus.Open)]
    [InlineData(OrderStatus.Served)]
    public async Task Only_a_ready_order_can_be_served(OrderStatus status)
    {
        SeedOrder(status, 1, OrderLineStatus.Ready);

        var result = await new NewServe.ServeOrderCommandHandler(new OrderRepository(_db), _user).Handle(new NewServe.ServeOrderCommand(1), default);

        Assert.False(result.Success);
        Assert.Equal(status, Reload().Status);
    }

    [Fact]
    public async Task Another_companys_order_is_not_found_when_serving()
    {
        SeedOrder(OrderStatus.Ready, 2, OrderLineStatus.Ready);

        var result = await new NewServe.ServeOrderCommandHandler(new OrderRepository(_db), _user).Handle(new NewServe.ServeOrderCommand(1), default);

        Assert.False(result.Success);
        Assert.Equal(OrderStatus.Ready, Reload().Status);
    }

    [Fact]
    public async Task The_other_serve_handler_answers_with_the_order_or_throws()
    {
        SeedOrder(OrderStatus.Ready, 1, OrderLineStatus.Ready);
        var handler = new OldServe.ServeOrderCommandHandler(new OrderRepository(_db), _user);

        var served = await handler.Handle(new OldServe.ServeOrderCommand(1), default);

        Assert.Equal("Served", served.Status);
        Assert.Equal(OrderStatus.Served, Reload().Status);
        _db.ChangeTracker.Clear();
        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(new OldServe.ServeOrderCommand(1), default));
        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(new OldServe.ServeOrderCommand(99), default));
    }
}
