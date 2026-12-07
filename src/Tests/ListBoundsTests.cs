using Application.Orders.Mapping;
using Domain.Entities;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Tests;

/// <summary>
/// What the lists no longer drag along: other companies' purchases, a user's whole notification history, and the legacy totals the orders
/// list repairs on the way out.
/// </summary>
public class ListBoundsTests
{
    private readonly DbContextOptions<AppDbContext> _options =
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;

    private AppDbContext NewContext() => new InMemoryAppDbContext(_options);

    // ---- stock purchases ----

    private void SeedPurchases()
    {
        using var db = NewContext();
        foreach (var company in new[] { 1, 2 })
        {
            db.Counterparties.Add(new Counterparty { Id = company, CompanyId = company, Name = $"Təchizatçı {company}" });
            db.Warehouses.Add(new Warehouse { Id = company, CompanyId = company, Name = $"Anbar {company}" });
        }
        for (var i = 1; i <= 3; i++)
            db.StockPurchases.Add(new StockPurchase { Id = i, CompanyId = 1, DocumentNo = $"P-{i}", CounterpartyId = 1, WarehouseId = 1 });
        for (var i = 4; i <= 5; i++)
            db.StockPurchases.Add(new StockPurchase { Id = i, CompanyId = 2, DocumentNo = $"P-{i}", CounterpartyId = 2, WarehouseId = 2 });
        db.SaveChanges();
    }

    [Fact]
    public async Task The_purchase_list_is_narrowed_to_the_company_in_the_database_newest_first()
    {
        SeedPurchases();
        using var db = NewContext();

        var own = await new StockPurchaseRepository(db).GetAllAsync(1, default);

        Assert.Equal(new[] { 3, 2, 1 }, own.Select(p => p.Id).ToArray());
        Assert.All(own, p => Assert.Equal(1, p.CompanyId));
        Assert.All(own, p => Assert.NotNull(p.Warehouse));
    }

    [Fact]
    public async Task A_purchase_list_with_no_company_is_every_company_for_the_super_admin()
    {
        SeedPurchases();
        using var db = NewContext();

        var all = await new StockPurchaseRepository(db).GetAllAsync(null, default);

        Assert.Equal(5, all.Count);
    }

    [Fact]
    public async Task The_purchase_list_is_read_only_so_it_tracks_nothing()
    {
        SeedPurchases();
        using var db = NewContext();

        await new StockPurchaseRepository(db).GetAllAsync(1, default);

        Assert.Empty(db.ChangeTracker.Entries());
    }

    // ---- notifications ----

    private void SeedNotifications()
    {
        using var db = NewContext();
        for (var i = 1; i <= 250; i++)
            db.Notifications.Add(new Notification { Id = i, UserId = 1, CompanyId = 1, Title = "t", Message = "m", Type = "Stock" });
        for (var i = 251; i <= 255; i++)
            db.Notifications.Add(new Notification { Id = i, UserId = 2, CompanyId = 1, Title = "t", Message = "m", Type = "Stock" });
        db.Notifications.Add(new Notification { Id = 256, UserId = 1, CompanyId = 2, Title = "t", Message = "m", Type = "Stock" });
        db.SaveChanges();
    }

    [Fact]
    public async Task A_users_notification_feed_is_the_newest_two_hundred()
    {
        SeedNotifications();
        using var db = NewContext();
        var repo = new NotificationRepository(db);

        var inCompany = await repo.GetByUserIdAsync(1, 1, default);
        var everywhere = await repo.GetAllForUserAsync(1, default);

        Assert.Equal(200, inCompany.Count);
        Assert.Equal(250, inCompany[0].Id);               // the newest of that company
        Assert.Equal(51, inCompany[^1].Id);
        Assert.Equal(200, everywhere.Count);
        Assert.Equal(256, everywhere[0].Id);              // across companies the newest is the other company's
        Assert.All(everywhere, n => Assert.Equal(1, n.UserId));
    }

    [Fact]
    public async Task A_short_feed_is_returned_whole()
    {
        SeedNotifications();
        using var db = NewContext();

        var feed = await new NotificationRepository(db).GetAllForUserAsync(2, default);

        Assert.Equal(5, feed.Count);
    }

    // ---- order totals repair ----

    private static Order OrderWith(bool paid, decimal total, decimal discount, params (int Id, int Qty, decimal Price, decimal Total, OrderLineStatus Status)[] lines)
    {
        var order = new Order { Id = 1, OrderNumber = "O-1", IsPaid = paid, TotalAmount = total, DiscountAmount = discount };
        foreach (var l in lines)
            order.Lines.Add(new OrderLine { Id = l.Id, Quantity = l.Qty, UnitPrice = l.Price, LineTotal = l.Total, Status = l.Status });
        return order;
    }

    [Fact]
    public void Totals_that_already_match_the_lines_are_left_alone()
    {
        var order = OrderWith(false, 25m, 0m, (1, 2, 10m, 20m, OrderLineStatus.Pending), (2, 1, 5m, 5m, OrderLineStatus.Pending));

        Assert.False(OrderTotalsRepair.Apply(new[] { order }));
        Assert.Equal(25m, order.TotalAmount);
    }

    [Fact]
    public void A_wrong_line_total_and_an_unpaid_order_total_are_corrected()
    {
        var order = OrderWith(false, 999m, 5m, (1, 2, 10m, 1m, OrderLineStatus.Pending));

        Assert.True(OrderTotalsRepair.Apply(new[] { order }));
        Assert.Equal(20m, order.Lines.Single().LineTotal);
        Assert.Equal(15m, order.TotalAmount);               // 20 minus the 5 discount
    }

    [Fact]
    public void A_paid_orders_total_is_never_rewritten_but_its_line_totals_are_checked()
    {
        var order = OrderWith(true, 18m, 0m, (1, 2, 10m, 20m, OrderLineStatus.Pending));

        Assert.False(OrderTotalsRepair.Apply(new[] { order }));
        Assert.Equal(18m, order.TotalAmount);               // what was charged stays
    }

    [Fact]
    public void Cancelled_lines_and_gifts_do_not_count_towards_the_total()
    {
        var order = OrderWith(false, 0m, 0m,
            (1, 1, 10m, 10m, OrderLineStatus.Pending),
            (2, 1, 7m, 7m, OrderLineStatus.Cancelled));
        order.Lines.Add(new OrderLine { Id = 3, Quantity = 1, UnitPrice = 4m, LineTotal = 0m, IsGift = true, Status = OrderLineStatus.Pending });

        Assert.True(OrderTotalsRepair.Apply(new[] { order }));
        Assert.Equal(10m, order.TotalAmount);               // the cancelled line is left out and the gift is free
    }

    [Fact]
    public void A_discount_larger_than_the_lines_never_makes_the_total_negative()
    {
        var order = OrderWith(false, 5m, 100m, (1, 1, 10m, 10m, OrderLineStatus.Pending));

        OrderTotalsRepair.Apply(new[] { order });

        Assert.Equal(0m, order.TotalAmount);
    }

    // ---- order response mapping ----

    [Fact]
    public void An_order_is_mapped_with_its_names_banquet_tables_and_distinct_lines()
    {
        var order = new Order
        {
            Id = 7, CompanyId = 1, OrderNumber = "O-7", RestaurantId = 1, TableId = 2, WaiterId = 3, Status = OrderStatus.Served,
            Restaurant = new Restaurant { Name = "Mərkəz" },
            Table = new RestaurantTable { Name = "Masa 2", HourlyRate = 12m },
            Waiter = new Employee { FirstName = "Aygün", LastName = "Əliyeva" },
            TotalAmount = 30m,
        };
        order.BanquetTables.Add(new OrderTable { TableId = 5, Table = new RestaurantTable { Name = "Masa 5", Capacity = 8, SectionId = 4 } });
        var menuItem = new MenuItem { Name = "Plov" };
        var line = new OrderLine { Id = 1, MenuItem = menuItem, Quantity = 2, UnitPrice = 15m, LineTotal = 30m };
        order.Lines.Add(line);
        order.Lines.Add(line);   // the same line joined twice by an Include

        var response = OrderResponseMapper.ToResponse(order);

        Assert.Equal("Mərkəz", response.RestaurantName);
        Assert.Equal("Masa 2", response.TableName);
        Assert.Equal(12m, response.TableHourlyRate);
        Assert.Equal("Aygün Əliyeva", response.WaiterName);
        Assert.Equal("Served", response.Status);
        var banquet = Assert.Single(response.BanquetTables);
        Assert.Equal((5, "Masa 5", 8, 4), (banquet.Id, banquet.Name, banquet.Capacity, banquet.SectionId));
        var mapped = Assert.Single(response.Lines);
        Assert.Equal("Plov", mapped.MenuItemName);
    }
}
