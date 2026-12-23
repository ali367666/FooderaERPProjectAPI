using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Orders.Commands.Create;
using Application.Orders.Dtos;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

public class CreateOrderTests
{
    private sealed class Fixture
    {
        public IOrderRepository Orders = Substitute.For<IOrderRepository>();
        public IRestaurantTableRepository Tables = Substitute.For<IRestaurantTableRepository>();
        public IEmployeeRepository Employees = Substitute.For<IEmployeeRepository>();
        public ICurrentUserService User = Substitute.For<ICurrentUserService>();
        public IAuditLogService Audit = Substitute.For<IAuditLogService>();
        public ICompanySettingsRepository Settings = Substitute.For<ICompanySettingsRepository>();

        public Fixture(Employee? waiter, RestaurantTable? table = null, bool tableBusy = false)
        {
            User.CompanyId.Returns(1);
            Employees.GetByIdAsync(Arg.Any<int>(), 1, Arg.Any<CancellationToken>()).Returns(waiter);
            Tables.GetByIdAsync(Arg.Any<int>(), 1, Arg.Any<CancellationToken>()).Returns(table);
            Orders.HasOpenOrderForTableAsync(Arg.Any<int>(), 1, Arg.Any<CancellationToken>()).Returns(tableBusy);
            Orders.ExistsByOrderNumberAsync(Arg.Any<string>(), 1, Arg.Any<CancellationToken>()).Returns(false);
        }

        public CreateOrderCommandHandler Handler() => new(Orders, Tables, Employees, User, Audit, Settings, NullLogger<CreateOrderCommandHandler>.Instance);
    }

    private static Employee Waiter(int companyId = 1) => new() { Id = 8, CompanyId = companyId, FirstName = "Ali", LastName = "Veli" };
    private static RestaurantTable Table(bool banquetSection = false) => new()
    {
        Id = 3, CompanyId = 1, RestaurantId = 2, Name = "T3", Section = banquetSection ? new RestaurantSection { Name = "Hall", IsBanquet = true } : null
    };

    private static CreateOrderCommand Cmd(int? tableId = 3, bool delivery = false, bool takeAway = false, string? note = "  hi  ") =>
        new(new CreateOrderRequest { RestaurantId = 2, TableId = tableId, WaiterId = 8, Note = note, GuestCount = 4, IsDelivery = delivery, IsTakeAway = takeAway, DeliveryAddress = " Baku ", DeliveryPhone = " 050 " });

    [Fact]
    public async Task A_table_order_starts_as_a_draft_for_the_callers_company()
    {
        var f = new Fixture(Waiter(), Table());

        var response = await f.Handler().Handle(Cmd(), default);

        await f.Orders.Received(1).AddAsync(
            Arg.Is<Order>(o => o.CompanyId == 1 && o.TableId == 3 && o.WaiterId == 8 && o.Status == OrderStatus.Draft
                               && o.Note == "hi" && o.GuestCount == 4 && o.TotalAmount == 0 && o.OrderNumber.StartsWith("ORD-")),
            Arg.Any<CancellationToken>());
        Assert.Equal("Draft", response.Status);
        Assert.Equal("Ali Veli", response.WaiterName);
    }

    [Fact]
    public async Task A_table_with_an_open_order_cannot_get_a_second_one()
    {
        var f = new Fixture(Waiter(), Table(), tableBusy: true);

        await Assert.ThrowsAnyAsync<Exception>(() => f.Handler().Handle(Cmd(), default));
        await f.Orders.DidNotReceive().AddAsync(Arg.Any<Order>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_table_is_refused()
    {
        var f = new Fixture(Waiter(), table: null);
        await Assert.ThrowsAnyAsync<Exception>(() => f.Handler().Handle(Cmd(), default));
    }

    [Fact]
    public async Task An_unknown_waiter_or_one_of_another_company_is_refused()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => new Fixture(null, Table()).Handler().Handle(Cmd(), default));
        await Assert.ThrowsAnyAsync<Exception>(() => new Fixture(Waiter(companyId: 2), Table()).Handler().Handle(Cmd(), default));
    }

    [Fact]
    public async Task A_delivery_order_gets_its_own_virtual_table_and_keeps_the_address()
    {
        var f = new Fixture(Waiter());

        await f.Handler().Handle(Cmd(tableId: null, delivery: true), default);

        await f.Tables.Received(1).AddAsync(Arg.Is<RestaurantTable>(t => t.Type == RestaurantTableType.Delivery && t.CompanyId == 1 && t.RestaurantId == 2), Arg.Any<CancellationToken>());
        await f.Orders.Received(1).AddAsync(Arg.Is<Order>(o => o.IsDelivery && o.DeliveryAddress == "Baku" && o.DeliveryPhone == "050"), Arg.Any<CancellationToken>());
        await f.Orders.DidNotReceive().HasOpenOrderForTableAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_take_away_order_gets_a_virtual_take_away_table_and_no_delivery_details()
    {
        var f = new Fixture(Waiter());

        await f.Handler().Handle(Cmd(tableId: null, takeAway: true), default);

        await f.Tables.Received(1).AddAsync(Arg.Is<RestaurantTable>(t => t.Type == RestaurantTableType.TakeAway), Arg.Any<CancellationToken>());
        await f.Orders.Received(1).AddAsync(Arg.Is<Order>(o => !o.IsDelivery && o.DeliveryAddress == null && o.DeliveryPhone == null), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_banquet_hall_table_always_makes_a_banquet_order()
    {
        var f = new Fixture(Waiter(), Table(banquetSection: true));

        await f.Handler().Handle(Cmd(), default);

        await f.Orders.Received(1).AddAsync(Arg.Is<Order>(o => o.IsBanquet), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_blank_note_is_stored_as_nothing()
    {
        var f = new Fixture(Waiter(), Table());
        await f.Handler().Handle(Cmd(note: "   "), default);
        await f.Orders.Received(1).AddAsync(Arg.Is<Order>(o => o.Note == null), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_failing_audit_log_does_not_fail_the_order()
    {
        var f = new Fixture(Waiter(), Table());
        f.Audit.LogAsync(Arg.Any<Application.Common.Models.AuditLogEntry>(), Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new InvalidOperationException("log down"));

        var response = await f.Handler().Handle(Cmd(), default);

        Assert.Equal("Draft", response.Status);
    }
}
