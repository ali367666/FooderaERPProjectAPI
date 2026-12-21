using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.İnterfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Orders.Commands.MoveTable;
using Domain.Constants;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using Xunit;
using Table = Domain.Entities.RestaurantTable;

namespace Tests;

public class MoveOrderTableTests
{
    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();
    private readonly IRestaurantTableRepository _tables = Substitute.For<IRestaurantTableRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly ICompanySettingsRepository _settings = Substitute.For<ICompanySettingsRepository>();
    private readonly IPrinterRepository _printers = Substitute.For<IPrinterRepository>();
    private readonly INetworkPrinterService _network = Substitute.For<INetworkPrinterService>();
    private readonly IEmployeeRepository _employees = Substitute.For<IEmployeeRepository>();
    private readonly Order _order;
    private readonly Table _old = new() { Id = 1, RestaurantId = 2, Name = "T1", IsOccupied = true };
    private readonly Table _new = new() { Id = 3, RestaurantId = 2, Name = "T3", Type = RestaurantTableType.Masa };

    public MoveOrderTableTests()
    {
        _user.CompanyId.Returns(1);
        _user.UserId.Returns(5);
        _user.HasPermission(AppPermissions.PosRedirectUser).Returns(true);
        _order = new Order { Id = 10, CompanyId = 1, RestaurantId = 2, TableId = 1, WaiterId = 7, Status = OrderStatus.Open };
        _orders.GetByIdAsync(10, 1, Arg.Any<CancellationToken>()).Returns(_order);
        _tables.GetByIdAsync(1, 1, Arg.Any<CancellationToken>()).Returns(_old);
        _tables.GetByIdAsync(3, 1, Arg.Any<CancellationToken>()).Returns(_new);
    }

    private Task<Application.Orders.Dtos.OrderResponse> Move(int newTableId = 3, int orderId = 10)
        => new MoveOrderTableCommandHandler(_orders, _tables, _user, _audit, _settings, _printers, _network, _employees)
            .Handle(new MoveOrderTableCommand(orderId, newTableId), default);

    [Fact]
    public async Task The_order_moves_the_old_table_is_freed_and_the_new_one_taken()
    {
        var r = await Move();

        Assert.Equal(3, _order.TableId);
        Assert.Equal(3, r.TableId);
        Assert.False(_old.IsOccupied);
        Assert.True(_new.IsOccupied);
        await _orders.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _audit.Received(1).LogAsync(Arg.Is<Application.Common.Models.AuditLogEntry>(a => a.ActionType == "MoveTable"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_failing_audit_does_not_block_the_move()
    {
        _audit.LogAsync(Arg.Any<Application.Common.Models.AuditLogEntry>(), Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new Exception("down"));

        await Move();

        Assert.Equal(3, _order.TableId);
    }

    [Theory]
    [InlineData(OrderStatus.Paid)]
    [InlineData(OrderStatus.Cancelled)]
    public async Task A_closed_order_cannot_be_moved(OrderStatus status)
    {
        _order.Status = status;
        await Assert.ThrowsAnyAsync<Exception>(() => Move());
        Assert.Equal(1, _order.TableId);
    }

    [Fact]
    public async Task Missing_order_same_table_and_a_banquet_order_are_refused()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => Move(orderId: 99));
        await Assert.ThrowsAnyAsync<Exception>(() => Move(newTableId: 1));

        _order.IsBanquet = true;
        await Assert.ThrowsAsync<BadRequestException>(() => Move());
        Assert.True(_old.IsOccupied);
    }

    [Fact]
    public async Task The_target_table_must_be_a_free_dining_table_of_the_same_branch()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => Move(newTableId: 99));

        _new.RestaurantId = 9;
        await Assert.ThrowsAnyAsync<Exception>(() => Move());
        _new.RestaurantId = 2;

        _new.Type = RestaurantTableType.Delivery;
        await Assert.ThrowsAnyAsync<Exception>(() => Move());
        _new.Type = RestaurantTableType.TakeAway;
        await Assert.ThrowsAnyAsync<Exception>(() => Move());
        _new.Type = RestaurantTableType.Masa;

        // the stored flag stays false when an order is opened, so only the open order tells
        _orders.HasOpenOrderForTableAsync(3, 1, Arg.Any<CancellationToken>()).Returns(true);
        var ex = await Assert.ThrowsAnyAsync<Exception>(() => Move());
        Assert.Contains("doludur", ex.Message);

        Assert.Equal(1, _order.TableId);
        await _orders.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_ordinary_order_cannot_go_to_a_banquet_hall_table()
    {
        _new.Section = new RestaurantSection { Id = 1, IsBanquet = true };

        await Assert.ThrowsAsync<BadRequestException>(() => Move());
        Assert.Equal(1, _order.TableId);
    }

    // ---- whose order it is ----

    [Fact]
    public async Task Without_the_redirect_permission_a_waiter_moves_only_their_own_orders()
    {
        _user.HasPermission(AppPermissions.PosRedirectUser).Returns(false);

        _employees.GetByUserIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(new Employee { Id = 8 });
        await Assert.ThrowsAsync<BadRequestException>(() => Move());

        _employees.GetByUserIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns((Employee?)null);
        await Assert.ThrowsAsync<BadRequestException>(() => Move());
        Assert.Equal(1, _order.TableId);

        _employees.GetByUserIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(new Employee { Id = 7 });
        await Move();
        Assert.Equal(3, _order.TableId);
    }

    // ---- transfer slip ----

    private Printer Printer(bool active = true) => new() { Id = 20, IpAddress = "10.0.0.5", Port = 9100, IsActive = active };

    private void KitchenLine(int? printerId = 20, bool printed = true)
    {
        _order.Lines.Add(new OrderLine
        {
            Id = 1, MenuItemId = 100, KitchenPrintedAt = printed ? DateTime.UtcNow : null, Status = OrderLineStatus.Pending,
            MenuItem = new MenuItem { Id = 100, Name = "Plov", PrinterId = printerId }
        });
        _printers.GetByIdAsync(20, 1, Arg.Any<CancellationToken>()).Returns(Printer());
    }

    [Fact]
    public async Task No_slip_is_printed_unless_the_setting_is_on()
    {
        KitchenLine();
        _settings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new CompanySettings { PrintTransferDocAuto = false });

        await Move();

        await _network.DidNotReceiveWithAnyArgs().PrintAsync(default!, default, default!, default);
    }

    [Fact]
    public async Task The_slip_goes_to_the_kitchen_printers_of_sent_lines_once_or_twice()
    {
        KitchenLine();
        _settings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new CompanySettings { PrintTransferDocAuto = true, PrintTransferDocDouble = true });

        await Move();

        await _network.Received(2).PrintAsync("10.0.0.5", 9100,
            Arg.Is<string>(s => s.Contains("MASA KÖÇÜRMƏ") && s.Contains("T1") && s.Contains("T3")),
            Arg.Any<CancellationToken>(), Arg.Any<PrinterLanguage>());
    }

    [Fact]
    public async Task Nothing_is_printed_for_unsent_lines_or_an_inactive_printer_and_an_offline_printer_does_not_block()
    {
        _settings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new CompanySettings { PrintTransferDocAuto = true });
        KitchenLine(printed: false);
        await Move();
        await _network.DidNotReceiveWithAnyArgs().PrintAsync(default!, default, default!, default);

        _order.TableId = 1;
        _old.IsOccupied = true;
        _new.IsOccupied = false;
        _order.Lines.First().KitchenPrintedAt = DateTime.UtcNow;
        _printers.GetByIdAsync(20, 1, Arg.Any<CancellationToken>()).Returns(Printer(active: false));
        await Move();
        await _network.DidNotReceiveWithAnyArgs().PrintAsync(default!, default, default!, default);

        _order.TableId = 1;
        _new.IsOccupied = false;
        _printers.GetByIdAsync(20, 1, Arg.Any<CancellationToken>()).Returns(Printer());
        _network.PrintAsync(default!, default, default!, default).ReturnsForAnyArgs(Task.FromException(new Exception("offline")));
        await Move();
        Assert.Equal(3, _order.TableId);
    }
}
