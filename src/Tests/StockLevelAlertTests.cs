using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Notifications;
using Application.Notifications.StockLevels;
using Application.StoreMode.Notifications;
using Application.StoreMode.Sales.Commands.CreateStoreSale;
using Domain.Entities.StoreMode;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Interceptors;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>Low-stock alerts: noted when a balance is saved, announced once when the minimum is crossed, and never able to fail the request.</summary>
public class StockLevelAlertTests
{
    private sealed record Op : IRequest<string>;

    private readonly StockLevelChangeQueue _queue = new();
    private readonly IStockAlertRepository _levels = Substitute.For<IStockAlertRepository>();
    private readonly IIdentityAdminService _identity = Substitute.For<IIdentityAdminService>();
    private readonly INotificationService _notifications = Substitute.For<INotificationService>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public StockLevelAlertTests()
    {
        _user.UserId.Returns(5);
        _user.CompanyId.Returns(1);
        _identity.GetUserIdsWithPermissionAsync(Arg.Any<int>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new List<int> { 5, 6 });
    }

    private StockLevelAlertBehavior<TRequest, string> Behavior<TRequest>() where TRequest : notnull => new(
        _queue, _levels,
        new StockNotifier(_identity, _notifications, _user, NullLogger<StockNotifier>.Instance),
        new StoreNotifier(_identity, _notifications, _user, NullLogger<StoreNotifier>.Instance),
        NullLogger<StockLevelAlertBehavior<TRequest, string>>.Instance);

    private Task<string> Run<TRequest>(TRequest request, params StockLevelChange[] changes) where TRequest : notnull =>
        Behavior<TRequest>().Handle(request, () => { _queue.Add(changes); return Task.FromResult("ok"); }, default);

    private void RestaurantLevel(decimal total, decimal minimum) =>
        _levels.GetRestaurantLevelAsync(10, Arg.Any<CancellationToken>()).Returns(new RestaurantStockLevel(1, "Un", UnitOfMeasure.Kg, total, minimum));

    private void StoreLevel(decimal quantity, decimal minimum) =>
        _levels.GetStoreLevelAsync(20, 3, Arg.Any<CancellationToken>()).Returns(new StoreStockLevel("Süd", "Əsas anbar", quantity, minimum));

    // ---- the behavior ----

    [Fact]
    public async Task Crossing_the_minimum_tells_every_holder_including_the_one_who_used_the_goods()
    {
        RestaurantLevel(total: 4, minimum: 5);

        await Run(new Op(), new StockLevelChange(false, 10, 1, -2));          // 6 -> 4

        await _notifications.Received(1).CreateAsync(5, 1, "Kritik qalıq", Arg.Is<string>(m => m.Contains("\"Un\"")), "LowStock", 10, "StockItem", 5, Arg.Any<CancellationToken>());
        await _notifications.Received(1).CreateAsync(6, 1, "Kritik qalıq", Arg.Any<string>(), "LowStock", 10, "StockItem", 5, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(3, 5, -1)]      // already below before this change: announced earlier, not again
    [InlineData(8, 5, -1)]      // still above the minimum
    [InlineData(4, 5, 2)]       // stock went up
    [InlineData(4, 0, -2)]      // no minimum set
    public async Task It_stays_quiet_unless_this_change_is_the_one_that_crosses_the_line(decimal total, decimal minimum, decimal delta)
    {
        RestaurantLevel(total, minimum);

        await Run(new Op(), new StockLevelChange(false, 10, 1, delta));

        await _notifications.DidNotReceiveWithAnyArgs().CreateAsync(default, default, default!, default!, default!, default, default, default, default);
    }

    [Fact]
    public async Task Moving_goods_between_warehouses_changes_no_total_so_no_alert()
    {
        RestaurantLevel(total: 4, minimum: 5);

        await Run(new Op(), new StockLevelChange(false, 10, 1, -2), new StockLevelChange(false, 10, 2, +2));

        await _notifications.DidNotReceiveWithAnyArgs().CreateAsync(default, default, default!, default!, default!, default, default, default, default);
    }

    [Fact]
    public async Task A_store_product_reaching_its_minimum_in_a_warehouse_is_announced_except_after_a_store_sale()
    {
        StoreLevel(quantity: 3, minimum: 3);

        await Run(new Op(), new StockLevelChange(true, 20, 3, -2));                         // 5 -> 3: reached
        await _notifications.Received(1).CreateAsync(6, 1, "Minimum stok", Arg.Any<string>(), "StoreLowStock", 20, "StoreProduct", 5, Arg.Any<CancellationToken>());

        _notifications.ClearReceivedCalls();
        await Run(new CreateStoreSaleCommand(null!), new StockLevelChange(true, 20, 3, -2));     // a sale announces its own
        await _notifications.DidNotReceiveWithAnyArgs().CreateAsync(default, default, default!, default!, default!, default, default, default, default);
    }

    [Fact]
    public async Task A_failed_request_drops_the_noted_changes_and_a_failed_alert_never_fails_the_request()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Behavior<Op>().Handle(new Op(), () => { _queue.Add(new[] { new StockLevelChange(false, 10, 1, -2) }); throw new InvalidOperationException("x"); }, default));
        Assert.Empty(_queue.TakeAll());

        _levels.GetRestaurantLevelAsync(10, Arg.Any<CancellationToken>()).Returns<Task<RestaurantStockLevel?>>(_ => throw new TimeoutException());
        Assert.Equal("ok", await Run(new Op(), new StockLevelChange(false, 10, 1, -2)));
    }

    // ---- the interceptor that notes the changes ----

    private AppDbContext Db() => new InMemoryAppDbContext(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .AddInterceptors(new StockLevelChangeInterceptor(_queue)).Options);

    [Fact]
    public async Task Saved_balance_changes_are_noted_as_the_difference_for_each_kind_of_change()
    {
        await using var db = Db();
        var stock = new WarehouseStock { CompanyId = 1, WarehouseId = 1, StockItemId = 10, Quantity = 8 };
        var store = new StoreStockBalance { CompanyId = 1, WarehouseId = 3, StoreProductId = 20, Quantity = 5, RowVersion = new byte[8] };
        db.WarehouseStocks.Add(stock);
        db.StoreStockBalances.Add(store);
        await db.SaveChangesAsync();
        Assert.Equal(new[] { 8m, 5m }, _queue.TakeAll().Select(c => c.Delta).OrderByDescending(d => d).ToArray());      // added

        stock.Quantity = 5;
        store.Quantity = 9;
        await db.SaveChangesAsync();
        var changes = _queue.TakeAll();
        Assert.Contains(new StockLevelChange(false, 10, 1, -3), changes);
        Assert.Contains(new StockLevelChange(true, 20, 3, 4), changes);

        db.WarehouseStocks.Remove(stock);
        await db.SaveChangesAsync();
        Assert.Equal(new StockLevelChange(false, 10, 1, -5), Assert.Single(_queue.TakeAll()));
    }

    [Fact]
    public async Task Unchanged_balances_and_other_entities_note_nothing()
    {
        await using var db = Db();
        var stock = new WarehouseStock { CompanyId = 1, WarehouseId = 1, StockItemId = 10, Quantity = 8 };
        db.WarehouseStocks.Add(stock);
        await db.SaveChangesAsync();
        _queue.TakeAll();

        stock.Quantity = 8;                                           // same value
        await db.SaveChangesAsync();

        Assert.Empty(_queue.TakeAll());
    }
}
