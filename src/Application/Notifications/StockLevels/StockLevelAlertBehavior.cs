using Application.Common.Helpers;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Notifications;
using Application.StoreMode.Sales.Commands.CreateStoreSale;
using Domain.Constants;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Notifications.StockLevels;

/// <summary>
/// After any request that took stock out, tells those who restock about the goods that have just reached
/// their critical level, whatever caused it (an order, a write-off, a return, a correction...). It runs
/// when the request is over, and a failed alert never fails the request.
/// </summary>
public sealed class StockLevelAlertBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly StockLevelChangeQueue _queue;
    private readonly IStockAlertRepository _repository;
    private readonly StockNotifier _restaurant;
    private readonly StoreNotifier _store;
    private readonly ILogger<StockLevelAlertBehavior<TRequest, TResponse>> _logger;

    public StockLevelAlertBehavior(
        StockLevelChangeQueue queue,
        IStockAlertRepository repository,
        StockNotifier restaurant,
        StoreNotifier store,
        ILogger<StockLevelAlertBehavior<TRequest, TResponse>> logger)
    {
        _queue = queue;
        _repository = repository;
        _restaurant = restaurant;
        _store = store;
        _logger = logger;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        TResponse response;
        try
        {
            response = await next();
        }
        catch
        {
            _queue.TakeAll();
            throw;
        }

        var changes = _queue.TakeAll();
        if (changes.Count == 0)
            return response;

        try
        {
            foreach (var item in changes.Where(x => !x.IsStore).GroupBy(x => x.ItemId))
                await CheckRestaurantAsync(item.Key, item.Sum(x => x.Delta), ct);

            // A store sale announces its own low stock.
            if (request is not CreateStoreSaleCommand)
            {
                foreach (var item in changes.Where(x => x.IsStore).GroupBy(x => (x.ItemId, x.WarehouseId)))
                    await CheckStoreAsync(item.Key.ItemId, item.Key.WarehouseId, item.Sum(x => x.Delta), ct);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Low stock alert failed after {Request}", typeof(TRequest).Name);
        }

        return response;
    }

    /// <summary>"Critical" as on the stock pages: the total over all warehouses is below the minimum.</summary>
    private async Task CheckRestaurantAsync(int stockItemId, decimal delta, CancellationToken ct)
    {
        // Moving goods between warehouses does not change the total.
        if (delta >= 0)
            return;

        var level = await _repository.GetRestaurantLevelAsync(stockItemId, ct);
        if (level is null || level.MinimumStock <= 0)
            return;

        // Announced once, when the line is crossed, not again on every later use.
        if (level.TotalQuantity >= level.MinimumStock || level.TotalQuantity - delta < level.MinimumStock)
            return;

        var unit = StockLabels.Unit(level.Unit);
        await _restaurant.NotifyLowStockAsync(
            AppPermissions.WarehouseStockView, level.CompanyId, "Kritik qalıq",
            $"\"{level.Name}\" kritik limitdən aşağı düşdü: qalıq {level.TotalQuantity:0.###} {unit}, minimum {level.MinimumStock:0.###} {unit}.",
            stockItemId, ct);
    }

    private async Task CheckStoreAsync(int productId, int warehouseId, decimal delta, CancellationToken ct)
    {
        if (delta >= 0)
            return;

        var level = await _repository.GetStoreLevelAsync(productId, warehouseId, ct);
        if (level is null || level.MinimumStock <= 0)
            return;

        if (level.Quantity > level.MinimumStock || level.Quantity - delta <= level.MinimumStock)
            return;

        await _store.NotifyHoldersAsync(
            AppPermissions.StoreStockView, "Minimum stok",
            $"\"{level.Name}\" ({level.WarehouseName}) minimuma çatdı: qalıq {level.Quantity:0.##}, minimum {level.MinimumStock:0.##}.",
            "StoreLowStock", productId, "StoreProduct", ct);
    }
}
