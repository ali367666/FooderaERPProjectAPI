using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.OrderLines.Commands.Add;
using Application.Orders.Dtos;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

public class AddOrderLineTests
{
    private sealed class Fixture
    {
        public IOrderRepository Orders = Substitute.For<IOrderRepository>();
        public IOrderLineRepository Lines = Substitute.For<IOrderLineRepository>();
        public IMenuItemRepository Menu = Substitute.For<IMenuItemRepository>();
        public IRecipeStockDeductionService Stock = Substitute.For<IRecipeStockDeductionService>();
        public ICurrentUserService User = Substitute.For<ICurrentUserService>();
        public ICompanySettingsRepository Settings = Substitute.For<ICompanySettingsRepository>();

        public Fixture(Order? order, MenuItem? item, CompanySettings? settings = null)
        {
            User.CompanyId.Returns(1);
            Orders.GetByIdAsync(Arg.Any<int>(), 1, Arg.Any<CancellationToken>()).Returns(order);
            Menu.GetByIdAsync(Arg.Any<int>(), 1, Arg.Any<CancellationToken>()).Returns(item);
            Settings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(settings);
        }

        public AddOrderLineCommandHandler Handler() => new(
            Orders, Lines, Menu, Stock, User, Substitute.For<IAuditLogService>(),
            NullLogger<AddOrderLineCommandHandler>.Instance, Settings);
    }

    private static Order Open(OrderStatus status = OrderStatus.Open) => new() { Id = 10, CompanyId = 1, Status = status, Table = new RestaurantTable { Name = "T" } };

    private static MenuItem Item(decimal price = 10m, PreparationType type = PreparationType.Kitchen) =>
        new() { Id = 5, Name = "Soup", Price = price, PreparationType = type };

    private static AddOrderLineCommand Cmd(int qty = 2, int? hold = null) =>
        new(new AddOrderLineRequest { OrderId = 10, MenuItemId = 5, Quantity = qty, HoldMinutes = hold, Note = "no salt" });

    [Fact]
    public async Task A_dish_of_another_branch_cannot_be_ordered()
    {
        var order = Open();
        order.RestaurantId = 1;
        var item = Item();
        item.Branches.Add(new MenuItemBranch { RestaurantId = 2 });

        await Assert.ThrowsAsync<Application.Common.Exceptions.BadRequestException>(() => new Fixture(order, item).Handler().Handle(Cmd(), default));
        Assert.Empty(order.Lines);
    }

    [Fact]
    public async Task A_line_is_added_priced_and_the_order_total_follows()
    {
        var order = Open();
        var f = new Fixture(order, Item(10m));

        await f.Handler().Handle(Cmd(3), default);

        var line = Assert.Single(order.Lines);
        Assert.Equal(3, line.Quantity);
        Assert.Equal(10m, line.UnitPrice);
        Assert.Equal(30m, line.LineTotal);
        Assert.Equal(30m, order.TotalAmount);
        Assert.Equal(OrderLineStatus.Pending, line.Status);
        await f.Orders.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await f.Stock.Received(1).DeductForOrderLineAsync(line, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_order_discount_is_taken_off_the_total()
    {
        var order = Open();
        order.DiscountAmount = 5m;
        await new Fixture(order, Item(10m)).Handler().Handle(Cmd(3), default);

        Assert.Equal(25m, order.TotalAmount);
    }

    [Fact]
    public async Task A_discount_bigger_than_the_lines_never_makes_the_total_negative()
    {
        var order = Open();
        order.DiscountAmount = 500m;
        await new Fixture(order, Item(10m)).Handler().Handle(Cmd(1), default);

        Assert.Equal(0m, order.TotalAmount);
    }

    [Fact]
    public async Task An_item_that_goes_nowhere_is_ready_at_once()
    {
        var order = Open();
        await new Fixture(order, Item(type: PreparationType.None)).Handler().Handle(Cmd(1), default);

        Assert.Equal(OrderLineStatus.Ready, order.Lines.Single().Status);
    }

    [Fact]
    public async Task The_station_price_wins_over_the_general_price_at_a_table()
    {
        var item = Item(10m);
        item.StationPrice = 8m;
        var order = Open();
        await new Fixture(order, item).Handler().Handle(Cmd(1), default);

        Assert.Equal(8m, order.Lines.Single().UnitPrice);
    }

    [Fact]
    public async Task A_delivery_order_uses_the_package_price()
    {
        var item = Item(10m);
        item.PackagePrice = 12m;
        var order = Open();
        order.IsDelivery = true;
        await new Fixture(order, item).Handler().Handle(Cmd(1), default);

        Assert.Equal(12m, order.Lines.Single().UnitPrice);
    }

    [Fact]
    public async Task A_banquet_order_sells_only_banquet_items_at_the_banquet_price()
    {
        var item = Item(10m);
        item.BanquetPrice = 25m;
        var order = Open();
        order.IsBanquet = true;
        await new Fixture(order, item).Handler().Handle(Cmd(2), default);
        Assert.Equal(25m, order.Lines.Single().UnitPrice);

        var notOnMenu = Open();
        notOnMenu.IsBanquet = true;
        await Assert.ThrowsAsync<BadRequestException>(() => new Fixture(notOnMenu, Item(10m)).Handler().Handle(Cmd(1), default));
    }

    [Fact]
    public async Task A_time_based_item_is_always_one_unit()
    {
        var item = Item(10m);
        item.IsTimeBased = true;
        var order = Open();
        await new Fixture(order, item).Handler().Handle(Cmd(5), default);

        Assert.Equal(1, order.Lines.Single().Quantity);
    }

    [Fact]
    public async Task A_hold_delays_the_line_by_the_given_minutes()
    {
        var order = Open();
        await new Fixture(order, Item()).Handler().Handle(Cmd(1, hold: 15), default);

        var until = order.Lines.Single().HoldUntilUtc;
        Assert.NotNull(until);
        Assert.InRange(until!.Value, DateTime.UtcNow.AddMinutes(14), DateTime.UtcNow.AddMinutes(16));
    }

    [Fact]
    public async Task A_set_adds_its_parts_as_free_child_lines_with_their_own_stock_deduction()
    {
        var part = new MenuItem { Id = 6, Name = "Fries", PreparationType = PreparationType.Kitchen };
        var set = Item(20m);
        set.IsSet = true;
        set.SetComponents.Add(new MenuItemSetComponent { ComponentMenuItemId = 6, ComponentMenuItem = part, Quantity = 2 });
        var order = Open();
        var f = new Fixture(order, set);

        await f.Handler().Handle(Cmd(3), default);

        Assert.Equal(2, order.Lines.Count);
        var child = order.Lines.Single(l => l.MenuItemId == 6);
        Assert.Equal(6, child.Quantity);      // 2 per set × 3 sets
        Assert.Equal(0m, child.UnitPrice);
        Assert.Equal(0m, child.LineTotal);
        Assert.Equal(60m, order.TotalAmount);  // only the set itself is charged
        await f.Stock.Received(2).DeductForOrderLineAsync(Arg.Any<OrderLine>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_set_leaves_out_what_the_orders_branch_does_not_sell()
    {
        var order = Open();
        var here = new MenuItem { Id = 6, Name = "Fries", PreparationType = PreparationType.Kitchen };
        here.Branches.Add(new MenuItemBranch { MenuItemId = 6, RestaurantId = order.RestaurantId });
        var elsewhere = new MenuItem { Id = 7, Name = "Fish", PreparationType = PreparationType.Kitchen };
        elsewhere.Branches.Add(new MenuItemBranch { MenuItemId = 7, RestaurantId = order.RestaurantId + 1 });
        var set = Item(20m);
        set.IsSet = true;
        set.SetComponents.Add(new MenuItemSetComponent { ComponentMenuItemId = 6, ComponentMenuItem = here, Quantity = 1 });
        set.SetComponents.Add(new MenuItemSetComponent { ComponentMenuItemId = 7, ComponentMenuItem = elsewhere, Quantity = 1 });

        await new Fixture(order, set).Handler().Handle(Cmd(1), default);

        Assert.Contains(order.Lines, l => l.MenuItemId == 6);
        Assert.DoesNotContain(order.Lines, l => l.MenuItemId == 7);
    }

    [Theory]
    [InlineData(OrderStatus.Paid)]
    [InlineData(OrderStatus.Cancelled)]
    public async Task A_paid_or_cancelled_order_takes_no_more_lines(OrderStatus status)
    {
        var order = Open(status);
        var f = new Fixture(order, Item());
        await Assert.ThrowsAnyAsync<Exception>(() => f.Handler().Handle(Cmd(), default));
        Assert.Empty(order.Lines);
        await f.Orders.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_locked_bill_takes_no_more_lines()
    {
        var order = Open();
        order.IsBillLocked = true;
        await Assert.ThrowsAsync<BadRequestException>(() => new Fixture(order, Item()).Handler().Handle(Cmd(), default));
    }

    [Fact]
    public async Task A_missing_order_or_menu_item_is_refused()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => new Fixture(null, Item()).Handler().Handle(Cmd(), default));
        await Assert.ThrowsAnyAsync<Exception>(() => new Fixture(Open(), null).Handler().Handle(Cmd(), default));
    }
}
