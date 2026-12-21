using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Fiscal.Models;
using Application.OrderLines.Commands.TimeBased;
using Application.Orders.Commands.RetryFiscal;
using Application.Orders.Commands.SetBanquet;
using Application.Orders.Commands.SetDeliveryDriver;
using Application.Orders.Commands.TableRental;
using Application.Orders.Dtos;
using Application.Orders.Queries.GetById;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using MediatR;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Persistence.Repositories;
using Xunit;

namespace Tests;

/// <summary>Table rental and time-based line timers, banquet menu switch, delivery driver and the fiscal retry. Real repositories on the InMemory database.</summary>
public class OrderTimersBanquetDriverFiscalTests
{
    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public OrderTimersBanquetDriverFiscalTests()
    {
        _user.CompanyId.Returns(1);
        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = 1, Name = "Mərkəz" });
        _db.RestaurantTables.Add(new RestaurantTable { Id = 1, CompanyId = 1, RestaurantId = 1, Name = "Bilyard", Capacity = 4, HourlyRate = 12m });
        _db.RestaurantTables.Add(new RestaurantTable { Id = 2, CompanyId = 1, RestaurantId = 1, Name = "Masa", Capacity = 4 });
        _db.Departments.Add(new Department { Id = 1, CompanyId = 1, Name = "Zal" });
        _db.Positions.Add(new Position { Id = 1, CompanyId = 1, Name = "Ofisiant" });
        _db.Employees.Add(new Employee { Id = 1, CompanyId = 1, FirstName = "Aygün", LastName = "Əliyeva", DepartmentId = 1, PositionId = 1, RestaurantId = 1 });
        _db.Employees.Add(new Employee { Id = 2, CompanyId = 1, FirstName = "Kamran", LastName = "Kuryer", DepartmentId = 1, PositionId = 1, RestaurantId = 1 });
        _db.Employees.Add(new Employee { Id = 3, CompanyId = 2, FirstName = "Başqa", LastName = "Şirkət", DepartmentId = 1, PositionId = 1, RestaurantId = 1 });
        _db.MenuItems.Add(new MenuItem { Id = 1, CompanyId = 1, Name = "Bilyard saatı", Price = 12m, IsTimeBased = true });
        _db.MenuItems.Add(new MenuItem { Id = 2, CompanyId = 1, Name = "Çay", Price = 2m });
        _db.SaveChanges();
    }

    private Order AddOrder(int id = 1, int table = 1, OrderStatus status = OrderStatus.Open, Action<Order>? tweak = null, params (int Id, int Item, decimal Price, OrderLineStatus Status)[] lines)
    {
        var o = new Order { Id = id, CompanyId = 1, OrderNumber = $"O-{id}", Status = status, RestaurantId = 1, TableId = table, WaiterId = 1, OpenedAt = DateTime.UtcNow };
        foreach (var l in lines)
            o.Lines.Add(new OrderLine { Id = l.Id, CompanyId = 1, MenuItemId = l.Item, Quantity = 1, UnitPrice = l.Price, LineTotal = l.Price, Status = l.Status });
        tweak?.Invoke(o);
        _db.Orders.Add(o);
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
        return o;
    }

    private Order Fresh(int id = 1) => _db.Orders.AsNoTracking().Include(o => o.Lines).Single(o => o.Id == id);

    // ---- table rental ----

    private StartTableRentalCommandHandler StartRental() => new(new OrderRepository(_db), _user);
    private StopTableRentalCommandHandler StopRental() => new(new OrderRepository(_db), _user);

    [Fact]
    public async Task Starting_the_table_timer_stamps_the_start_and_returns_the_order()
    {
        AddOrder();

        var r = await StartRental().Handle(new StartTableRentalCommand(1), default);

        Assert.NotNull(Fresh().TableRentalStartedAt);
        Assert.Equal((12m, "Bilyard"), (r.TableHourlyRate, r.TableName));
        Assert.NotNull(r.TableRentalStartedAt);
    }

    [Fact]
    public async Task The_table_timer_cannot_start_without_an_hourly_rate_twice_or_on_a_finished_order()
    {
        AddOrder(1, table: 2);
        AddOrder(2, status: OrderStatus.Paid);
        AddOrder(3, tweak: o => o.TableRentalStartedAt = DateTime.UtcNow.AddMinutes(-5));

        await Assert.ThrowsAnyAsync<Exception>(() => StartRental().Handle(new StartTableRentalCommand(1), default));
        await Assert.ThrowsAnyAsync<Exception>(() => StartRental().Handle(new StartTableRentalCommand(2), default));
        await Assert.ThrowsAnyAsync<Exception>(() => StartRental().Handle(new StartTableRentalCommand(3), default));
        await Assert.ThrowsAnyAsync<Exception>(() => StartRental().Handle(new StartTableRentalCommand(99), default));
        Assert.Null(Fresh(1).TableRentalStartedAt);
    }

    [Fact]
    public async Task Stopping_the_table_timer_charges_the_hourly_rate_for_the_time_that_passed()
    {
        AddOrder(tweak: o => o.TableRentalStartedAt = DateTime.UtcNow.AddMinutes(-90));

        var r = await StopRental().Handle(new StopTableRentalCommand(1), default);

        Assert.NotNull(r.TableRentalStoppedAt);
        Assert.InRange(r.TableRentalAmount!.Value, 17.9m, 18.1m);                 // 1.5 h at 12.00
        Assert.Equal(r.TableRentalAmount, Fresh().TableRentalAmount);
    }

    [Fact]
    public async Task The_table_timer_cannot_stop_when_it_never_started_was_already_stopped_or_the_order_is_finished()
    {
        AddOrder(1);
        AddOrder(2, tweak: o => { o.TableRentalStartedAt = DateTime.UtcNow.AddHours(-1); o.TableRentalStoppedAt = DateTime.UtcNow; });
        AddOrder(3, status: OrderStatus.Cancelled, tweak: o => o.TableRentalStartedAt = DateTime.UtcNow.AddHours(-1));

        await Assert.ThrowsAnyAsync<Exception>(() => StopRental().Handle(new StopTableRentalCommand(1), default));
        await Assert.ThrowsAnyAsync<Exception>(() => StopRental().Handle(new StopTableRentalCommand(2), default));
        await Assert.ThrowsAnyAsync<Exception>(() => StopRental().Handle(new StopTableRentalCommand(3), default));
        await Assert.ThrowsAnyAsync<Exception>(() => StopRental().Handle(new StopTableRentalCommand(99), default));
    }

    private PauseTableRentalCommandHandler PauseRental() => new(new OrderRepository(_db), _user);
    private ResumeTableRentalCommandHandler ResumeRental() => new(new OrderRepository(_db), _user);

    [Fact]
    public async Task Pausing_stamps_the_pause_and_resuming_moves_the_start_forward_by_the_pause_length()
    {
        var started = DateTime.UtcNow.AddMinutes(-60);
        AddOrder(tweak: o => o.TableRentalStartedAt = started);

        var paused = await PauseRental().Handle(new PauseTableRentalCommand(1), default);
        Assert.NotNull(paused.TableRentalPausedAt);
        Assert.Null(paused.TableRentalStoppedAt);

        var pausedAt = Fresh().TableRentalPausedAt!.Value;
        var tracked = _db.Orders.Single(o => o.Id == 1);
        tracked.TableRentalPausedAt = pausedAt.AddMinutes(-30);   // pretend the pause began 30 minutes ago
        _db.SaveChanges();

        var resumed = await ResumeRental().Handle(new ResumeTableRentalCommand(1), default);
        Assert.Null(resumed.TableRentalPausedAt);
        Assert.True(resumed.TableRentalStartedAt > started.AddMinutes(29));   // the 30 paused minutes are not counted
    }

    [Fact]
    public async Task Stopping_a_paused_timer_ends_it_where_it_paused()
    {
        var paused = DateTime.UtcNow.AddMinutes(-30);
        AddOrder(tweak: o => { o.TableRentalStartedAt = DateTime.UtcNow.AddMinutes(-90); o.TableRentalPausedAt = paused; });

        var r = await StopRental().Handle(new StopTableRentalCommand(1), default);

        Assert.Equal(paused, r.TableRentalStoppedAt);
        Assert.Null(r.TableRentalPausedAt);
        Assert.InRange(r.TableRentalAmount!.Value, 11.9m, 12.1m);      // 1 h counted at 12.00
    }

    [Fact]
    public async Task Pause_and_resume_refuse_wrong_states()
    {
        AddOrder(1);                                                                           // never started
        AddOrder(2, tweak: o => { o.TableRentalStartedAt = DateTime.UtcNow.AddHours(-1); o.TableRentalPausedAt = DateTime.UtcNow; });
        AddOrder(3, tweak: o => o.TableRentalStartedAt = DateTime.UtcNow.AddHours(-1));        // running
        AddOrder(4, status: OrderStatus.Paid, tweak: o => o.TableRentalStartedAt = DateTime.UtcNow.AddHours(-1));

        await Assert.ThrowsAnyAsync<Exception>(() => PauseRental().Handle(new PauseTableRentalCommand(1), default));
        await Assert.ThrowsAnyAsync<Exception>(() => PauseRental().Handle(new PauseTableRentalCommand(2), default));
        await Assert.ThrowsAnyAsync<Exception>(() => PauseRental().Handle(new PauseTableRentalCommand(4), default));
        await Assert.ThrowsAnyAsync<Exception>(() => ResumeRental().Handle(new ResumeTableRentalCommand(1), default));
        await Assert.ThrowsAnyAsync<Exception>(() => ResumeRental().Handle(new ResumeTableRentalCommand(3), default));
    }

    // ---- time-based lines ----

    private StartTimeBasedLineCommandHandler StartLine() => new(new OrderLineRepository(_db), new OrderRepository(_db), _user);
    private StopTimeBasedLineCommandHandler StopLine() => new(new OrderLineRepository(_db), new OrderRepository(_db), _user);

    [Fact]
    public async Task Starting_a_time_based_line_stamps_its_start()
    {
        AddOrder(lines: new[] { (10, 1, 12m, OrderLineStatus.Pending) });

        var r = await StartLine().Handle(new StartTimeBasedLineCommand(10), default);

        Assert.NotNull(Fresh().Lines.Single().TimeBasedStartedAt);
        Assert.True(r.Lines.Single().IsTimeBased);
    }

    [Fact]
    public async Task A_line_that_is_not_time_based_or_already_running_cannot_start_and_neither_can_one_on_a_finished_order()
    {
        AddOrder(1, lines: new[] { (10, 2, 2m, OrderLineStatus.Pending) });
        AddOrder(2, lines: new[] { (20, 1, 12m, OrderLineStatus.Pending) }, tweak: o => o.Lines.Single().TimeBasedStartedAt = DateTime.UtcNow);
        AddOrder(3, status: OrderStatus.Paid, lines: new[] { (30, 1, 12m, OrderLineStatus.Pending) });

        await Assert.ThrowsAnyAsync<Exception>(() => StartLine().Handle(new StartTimeBasedLineCommand(10), default));
        await Assert.ThrowsAnyAsync<Exception>(() => StartLine().Handle(new StartTimeBasedLineCommand(20), default));
        await Assert.ThrowsAnyAsync<Exception>(() => StartLine().Handle(new StartTimeBasedLineCommand(30), default));
        await Assert.ThrowsAnyAsync<Exception>(() => StartLine().Handle(new StartTimeBasedLineCommand(99), default));
    }

    [Fact]
    public async Task Stopping_a_time_based_line_prices_it_by_the_hours_and_brings_the_order_total_in_line_with_the_discount()
    {
        AddOrder(
            tweak: o => { o.DiscountAmount = 3m; o.Lines.First(l => l.Id == 10).TimeBasedStartedAt = DateTime.UtcNow.AddMinutes(-30); },
            lines: new[] { (10, 1, 12m, OrderLineStatus.Pending), (11, 2, 2m, OrderLineStatus.Pending), (12, 2, 50m, OrderLineStatus.Cancelled) });

        var r = await StopLine().Handle(new StopTimeBasedLineCommand(10), default);

        var line = r.Lines.Single(l => l.Id == 10);
        Assert.InRange(line.LineTotal, 5.9m, 6.1m);                               // half an hour at 12.00
        Assert.NotNull(line.TimeBasedStoppedAt);
        Assert.InRange(r.TotalAmount, 4.9m, 5.1m);                                // 6 + 2 − 3; the cancelled line is left out
    }

    [Fact]
    public async Task A_time_based_line_cannot_stop_when_it_never_started_was_stopped_or_the_order_is_finished()
    {
        AddOrder(1, lines: new[] { (10, 1, 12m, OrderLineStatus.Pending) });
        AddOrder(2, lines: new[] { (20, 1, 12m, OrderLineStatus.Pending) }, tweak: o => { var l = o.Lines.Single(); l.TimeBasedStartedAt = DateTime.UtcNow.AddHours(-1); l.TimeBasedStoppedAt = DateTime.UtcNow; });
        AddOrder(3, status: OrderStatus.Cancelled, lines: new[] { (30, 1, 12m, OrderLineStatus.Pending) }, tweak: o => o.Lines.Single().TimeBasedStartedAt = DateTime.UtcNow.AddHours(-1));

        await Assert.ThrowsAnyAsync<Exception>(() => StopLine().Handle(new StopTimeBasedLineCommand(10), default));
        await Assert.ThrowsAnyAsync<Exception>(() => StopLine().Handle(new StopTimeBasedLineCommand(20), default));
        await Assert.ThrowsAnyAsync<Exception>(() => StopLine().Handle(new StopTimeBasedLineCommand(30), default));
    }

    // ---- banquet menu ----

    private readonly IMediator _mediator = Substitute.For<IMediator>();

    private SetOrderBanquetCommandHandler Banquet() => new(new OrderRepository(_db), new RestaurantTableRepository(_db), _user, _mediator);

    private void MediatorReturnsOrder() =>
        _mediator.Send(Arg.Any<GetOrderByIdQuery>(), Arg.Any<CancellationToken>()).Returns(ci => new OrderResponse { Id = ci.Arg<GetOrderByIdQuery>().Id });

    [Fact]
    public async Task An_empty_order_switches_to_the_banquet_menu_and_back_and_the_fresh_order_is_returned()
    {
        MediatorReturnsOrder();
        AddOrder();

        var on = await Banquet().Handle(new SetOrderBanquetCommand(1, true), default);
        Assert.True(Fresh().IsBanquet);
        Assert.Equal(1, on.Id);

        await Banquet().Handle(new SetOrderBanquetCommand(1, false), default);
        Assert.False(Fresh().IsBanquet);
    }

    [Fact]
    public async Task Switching_the_menu_needs_the_order_to_be_empty_but_cancelled_lines_do_not_count()
    {
        MediatorReturnsOrder();
        AddOrder(1, lines: new[] { (10, 2, 2m, OrderLineStatus.Pending) });
        AddOrder(2, lines: new[] { (20, 2, 2m, OrderLineStatus.Cancelled) });

        await Assert.ThrowsAsync<BadRequestException>(() => Banquet().Handle(new SetOrderBanquetCommand(1, true), default));
        Assert.False(Fresh(1).IsBanquet);

        await Banquet().Handle(new SetOrderBanquetCommand(2, true), default);
        Assert.True(Fresh(2).IsBanquet);
    }

    [Fact]
    public async Task An_order_of_a_banquet_hall_cannot_leave_the_banquet_menu()
    {
        MediatorReturnsOrder();
        _db.RestaurantSections.Add(new RestaurantSection { Id = 1, CompanyId = 1, RestaurantId = 1, Name = "Banket zalı", IsBanquet = true });
        _db.RestaurantTables.Add(new RestaurantTable { Id = 3, CompanyId = 1, RestaurantId = 1, Name = "Zal 1", Capacity = 40, SectionId = 1 });
        _db.SaveChanges();
        AddOrder(table: 3, tweak: o => o.IsBanquet = true);

        await Assert.ThrowsAsync<BadRequestException>(() => Banquet().Handle(new SetOrderBanquetCommand(1, false), default));
        Assert.True(Fresh().IsBanquet);
    }

    [Fact]
    public async Task Setting_the_menu_it_already_has_changes_nothing_and_a_finished_or_missing_order_is_refused()
    {
        MediatorReturnsOrder();
        AddOrder(1, lines: new[] { (10, 2, 2m, OrderLineStatus.Pending) });             // same menu: allowed even with lines
        AddOrder(2, status: OrderStatus.Paid);

        await Banquet().Handle(new SetOrderBanquetCommand(1, false), default);
        await Assert.ThrowsAsync<BadRequestException>(() => Banquet().Handle(new SetOrderBanquetCommand(2, true), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Banquet().Handle(new SetOrderBanquetCommand(99, true), default));
    }

    // ---- delivery driver ----

    private SetOrderDeliveryDriverCommandHandler Driver() => new(new OrderRepository(_db), new EmployeeRepository(_db), _user);

    [Fact]
    public async Task A_courier_is_assigned_to_a_delivery_order_and_can_be_cleared()
    {
        AddOrder(tweak: o => o.IsDelivery = true);

        var set = await Driver().Handle(new SetOrderDeliveryDriverCommand(1, 2), default);
        Assert.Equal((2, "Kamran Kuryer"), (set.DeliveryDriverEmployeeId, set.DeliveryDriverName));

        var cleared = await Driver().Handle(new SetOrderDeliveryDriverCommand(1, null), default);
        Assert.Null(cleared.DeliveryDriverEmployeeId);
        Assert.Null(Fresh().DeliveryDriverEmployeeId);
        await Driver().Handle(new SetOrderDeliveryDriverCommand(1, 2), default);
        Assert.Null((await Driver().Handle(new SetOrderDeliveryDriverCommand(1, 0), default)).DeliveryDriverEmployeeId);     // zero clears too
    }

    [Fact]
    public async Task A_courier_is_refused_for_a_dine_in_order_a_finished_one_a_missing_order_or_an_employee_of_another_company()
    {
        AddOrder(1);
        AddOrder(2, status: OrderStatus.Paid, tweak: o => o.IsDelivery = true);
        AddOrder(3, tweak: o => o.IsDelivery = true);

        await Assert.ThrowsAnyAsync<Exception>(() => Driver().Handle(new SetOrderDeliveryDriverCommand(1, 2), default));
        await Assert.ThrowsAnyAsync<Exception>(() => Driver().Handle(new SetOrderDeliveryDriverCommand(2, 2), default));
        await Assert.ThrowsAnyAsync<Exception>(() => Driver().Handle(new SetOrderDeliveryDriverCommand(99, 2), default));
        await Assert.ThrowsAnyAsync<Exception>(() => Driver().Handle(new SetOrderDeliveryDriverCommand(3, 3), default));
        await Assert.ThrowsAnyAsync<Exception>(() => Driver().Handle(new SetOrderDeliveryDriverCommand(3, 99), default));
        Assert.Null(Fresh(3).DeliveryDriverEmployeeId);
    }

    // ---- fiscal retry ----

    private readonly IRestaurantFiscalService _fiscal = Substitute.For<IRestaurantFiscalService>();

    private RetryOrderFiscalCommandHandler Retry() => new(new OrderRepository(_db), _fiscal, _user);

    [Fact]
    public async Task Retrying_the_fiscal_register_returns_what_the_register_answered()
    {
        AddOrder();
        _fiscal.RegisterOrderAsync(1, Arg.Any<CancellationToken>(), true).Returns(FiscalResult.Confirmed("F-77"));

        var r = await Retry().Handle(new RetryOrderFiscalCommand(1), default);

        Assert.Equal(((int)StoreFiscalStatus.Confirmed, "F-77", null), (r.Status, r.ReceiptNo, r.Error));
    }

    [Fact]
    public async Task A_failed_retry_reports_the_error_and_an_order_with_nothing_to_send_is_refused()
    {
        AddOrder(1);
        AddOrder(2);
        _fiscal.RegisterOrderAsync(1, Arg.Any<CancellationToken>(), true).Returns(FiscalResult.Failed("printer offline"));
        _fiscal.RegisterOrderAsync(2, Arg.Any<CancellationToken>(), true).Returns((FiscalResult?)null);

        var failed = await Retry().Handle(new RetryOrderFiscalCommand(1), default);

        Assert.Equal(((int)StoreFiscalStatus.Failed, "printer offline"), (failed.Status, failed.Error));
        await Assert.ThrowsAsync<BadRequestException>(() => Retry().Handle(new RetryOrderFiscalCommand(2), default));
    }

    [Fact]
    public async Task The_fiscal_retry_is_not_found_for_another_companys_order_unless_the_user_is_a_super_admin()
    {
        _db.Orders.Add(new Order { Id = 5, CompanyId = 2, OrderNumber = "O-5", RestaurantId = 1, TableId = 1, WaiterId = 1, OpenedAt = DateTime.UtcNow });
        _db.SaveChanges();
        _fiscal.RegisterOrderAsync(5, Arg.Any<CancellationToken>(), true).Returns(FiscalResult.Confirmed("F-1"));

        await Assert.ThrowsAsync<NotFoundException>(() => Retry().Handle(new RetryOrderFiscalCommand(5), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Retry().Handle(new RetryOrderFiscalCommand(99), default));
        await _fiscal.DidNotReceiveWithAnyArgs().RegisterOrderAsync(default, default, default);

        _user.IsSuperAdmin.Returns(true);
        Assert.Equal("F-1", (await Retry().Handle(new RetryOrderFiscalCommand(5), default)).ReceiptNo);
    }
}
