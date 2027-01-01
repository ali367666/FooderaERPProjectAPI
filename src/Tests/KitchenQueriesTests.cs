using Application.Common.Interfaces;
using Application.Kitchen.Queries;
using Application.Kitchen.Queries.GetKitchenCards;
using Application.Kitchen.Queries.GetKitchenLines;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Persistence.Repositories;
using Xunit;

namespace Tests;

/// <summary>What the kitchen screen lists and its three cards. Real repositories on the InMemory database.</summary>
public class KitchenQueriesTests
{
    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private int _next = 100;

    public KitchenQueriesTests()
    {
        _user.CompanyId.Returns(1);
        _db.MenuItems.Add(new MenuItem { Id = 1, CompanyId = 1, Name = "Plov" });
        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = 1, Name = "Mərkəz" });
        _db.Restaurants.Add(new Restaurant { Id = 2, CompanyId = 1, Name = "Sahil" });
        _db.Restaurants.Add(new Restaurant { Id = 3, CompanyId = 2, Name = "Başqa" });
        _db.RestaurantTables.Add(new RestaurantTable { Id = 1, CompanyId = 1, RestaurantId = 1, Name = "Masa 1", Capacity = 4 });
        _db.RestaurantTables.Add(new RestaurantTable { Id = 2, CompanyId = 1, RestaurantId = 2, Name = "Masa 2", Capacity = 4 });
        _db.RestaurantTables.Add(new RestaurantTable { Id = 3, CompanyId = 2, RestaurantId = 3, Name = "Masa 3", Capacity = 4 });
        _db.Employees.Add(new Employee { Id = 1, CompanyId = 1, FirstName = "Aygün", LastName = "Əliyeva" });
        _db.SaveChanges();
        Settings(kitchenApproval: true);
        _db.CompanySettings.Add(new CompanySettings { CompanyId = 2, KitchenApprovalRequired = true });
        _db.SaveChanges();
    }

    private Order AddOrder(int id, int restaurant, OrderStatus status = OrderStatus.Open, int company = 1, int waiter = 1, DateTime? openedAt = null, DateTime? hold = null)
    {
        var o = new Order
        {
            Id = id, CompanyId = company, OrderNumber = $"O-{id}", Status = status, RestaurantId = restaurant, TableId = restaurant,
            WaiterId = waiter, OpenedAt = openedAt ?? DateTime.UtcNow, HoldUntilUtc = hold,
        };
        _db.Orders.Add(o);
        _db.SaveChanges();
        return o;
    }

    private OrderLine AddLine(int orderId, OrderLineStatus status = OrderLineStatus.Pending, PreparationType type = PreparationType.Kitchen,
        int company = 1, DateTime? started = null, DateTime? ready = null)
    {
        var l = new OrderLine
        {
            Id = _next++, CompanyId = company, OrderId = orderId, MenuItemId = 1, Quantity = 2, Status = status, PreparationType = type,
            Note = "az duzlu", KitchenStartedAtUtc = started, KitchenReadyAtUtc = ready,
        };
        _db.OrderLines.Add(l);
        _db.SaveChanges();
        return l;
    }

    private void Settings(bool kitchenApproval)
    {
        var settings = _db.CompanySettings.Local.FirstOrDefault(x => x.CompanyId == 1)
                       ?? _db.CompanySettings.Add(new CompanySettings { CompanyId = 1 }).Entity;
        settings.KitchenApprovalRequired = kitchenApproval;
        _db.SaveChanges();
    }

    private GetKitchenLinesQueryHandler Lines() => new(new OrderLineRepository(_db), new CompanySettingsRepository(_db), _user);
    private GetKitchenOrdersQueryHandler Orders() => new(new OrderLineRepository(_db), new CompanySettingsRepository(_db), _user);
    private GetKitchenCardsQueryHandler Cards() => new(new OrderLineRepository(_db), new CompanySettingsRepository(_db), _user);

    // ---- one restaurant's kitchen screen ----

    [Fact]
    public async Task The_kitchen_screen_lists_the_open_kitchen_lines_of_the_restaurant_with_their_order_table_and_waiter()
    {
        AddOrder(1, 1);
        var line = AddLine(1);

        var r = Assert.Single(await Lines().Handle(new GetKitchenLinesQuery(1), default));

        Assert.Equal((line.Id, 1, "O-1", "Masa 1", "Mərkəz"), (r.OrderLineId, r.OrderId, r.OrderNumber, r.TableName, r.RestaurantName));
        Assert.Equal(("Plov", 2, "az duzlu", "Aygün Əliyeva"), (r.MenuItemName, r.Quantity, r.Note, r.WaiterName));
        Assert.Equal(OrderLineStatus.Pending, r.KitchenStatus);
    }

    [Fact]
    public async Task The_kitchen_screen_leaves_out_drafts_held_orders_bar_lines_served_and_cancelled_lines_and_other_branches_and_companies()
    {
        AddOrder(1, 1);
        var shown = AddLine(1, OrderLineStatus.InPreparation);
        AddLine(1, OrderLineStatus.Ready);                                     // a ready line still waits to be served
        AddLine(1, OrderLineStatus.Served);
        AddLine(1, OrderLineStatus.Cancelled);
        AddLine(1, type: PreparationType.Bar);
        AddOrder(2, 1, OrderStatus.Draft); AddLine(2);
        AddOrder(3, 1, hold: DateTime.UtcNow.AddHours(1)); AddLine(3);
        AddOrder(4, 2); AddLine(4);
        AddOrder(5, 3, company: 2); AddLine(5, company: 2);

        var ids = (await Lines().Handle(new GetKitchenLinesQuery(1), default)).Select(x => x.OrderLineId).ToList();

        Assert.Equal(2, ids.Count);
        Assert.Contains(shown.Id, ids);
    }

    [Fact]
    public async Task The_kitchen_screen_is_empty_when_the_company_prints_the_ticket_without_kitchen_approval()
    {
        Settings(kitchenApproval: false);
        AddOrder(1, 1); AddLine(1);

        Assert.Empty(await Lines().Handle(new GetKitchenLinesQuery(1), default));
        Assert.Empty(await Orders().Handle(new GetKitchenOrdersQuery(null), default));
    }

    // ---- the whole company's kitchen ----

    [Fact]
    public async Task The_company_kitchen_lists_every_branch_oldest_line_first_and_skips_finished_orders()
    {
        var now = DateTime.UtcNow;
        AddOrder(1, 1, openedAt: now.AddMinutes(-5)); var b = AddLine(1);
        AddOrder(2, 2, openedAt: now.AddMinutes(-20)); var a = AddLine(2);
        AddOrder(3, 1, OrderStatus.Paid); AddLine(3);
        AddOrder(4, 1, OrderStatus.Served); AddLine(4);
        AddOrder(5, 1, OrderStatus.Cancelled); AddLine(5);
        AddOrder(6, 3, company: 2); AddLine(6, company: 2);

        var r = await Orders().Handle(new GetKitchenOrdersQuery(null), default);

        Assert.Equal(new[] { b.Id, a.Id }, r.Select(x => x.OrderLineId).ToArray());          // by when the line was made, oldest first
    }

    [Fact]
    public async Task Only_a_super_admin_can_look_at_another_companys_kitchen()
    {
        AddOrder(5, 3, company: 2); AddLine(5, company: 2);
        AddOrder(1, 1); AddLine(1);

        Assert.Single(await Orders().Handle(new GetKitchenOrdersQuery(2), default), x => x.RestaurantName == "Mərkəz");

        _user.IsSuperAdmin.Returns(true);
        var other = Assert.Single(await Orders().Handle(new GetKitchenOrdersQuery(2), default));
        Assert.Equal("Başqa", other.RestaurantName);
    }

    // ---- cards ----

    [Fact]
    public async Task The_cards_count_orders_waiting_and_in_preparation_and_the_average_time_and_the_orders_completed_today()
    {
        var now = DateTime.UtcNow;
        AddOrder(1, 1); AddLine(1, OrderLineStatus.Pending); AddLine(1, OrderLineStatus.Pending);       // one order waiting
        AddOrder(2, 1); AddLine(2, OrderLineStatus.InPreparation, started: now.AddMinutes(-5));
        AddOrder(3, 1);
        AddLine(3, OrderLineStatus.Ready, started: now.AddMinutes(-30), ready: now.AddMinutes(-20));    // 10 min
        AddLine(3, OrderLineStatus.Ready, started: now.AddMinutes(-30), ready: now.AddMinutes(-10));    // 20 min -> average 15
        AddOrder(4, 1); AddLine(4, OrderLineStatus.Ready, started: now.AddMinutes(-9), ready: now.AddMinutes(-8));
        AddLine(4, OrderLineStatus.Pending);                                                              // not completed: one line is left

        var c = await Cards().Handle(new GetKitchenCardsQuery(null), default);

        Assert.Equal(2, c.Waiting);                // orders 1 and 4 wait; 2 is preparing; 3 is done
        Assert.Equal(1, c.Preparing);
        Assert.Equal(1, c.CompletedToday);
        Assert.Equal(10, c.AveragePreparationMinutes);   // (10 + 20 + 1) / 3 = 10.3
    }

    [Fact]
    public async Task The_cards_are_empty_with_no_average_when_nothing_was_prepared_and_can_be_limited_to_one_branch()
    {
        var empty = await Cards().Handle(new GetKitchenCardsQuery(null), default);
        Assert.Equal((0, 0, 0), (empty.Waiting, empty.Preparing, empty.CompletedToday));
        Assert.Null(empty.AveragePreparationMinutes);

        AddOrder(1, 1); AddLine(1);
        AddOrder(2, 2); AddLine(2); AddLine(2, OrderLineStatus.InPreparation);

        Assert.Equal(2, (await Cards().Handle(new GetKitchenCardsQuery(null), default)).Waiting);
        var branch = await Cards().Handle(new GetKitchenCardsQuery(1), default);
        Assert.Equal((1, 0), (branch.Waiting, branch.Preparing));
    }
}
