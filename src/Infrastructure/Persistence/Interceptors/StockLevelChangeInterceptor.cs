using Application.Notifications.StockLevels;
using Domain.Entities.StoreMode;
using Domain.Entities.WarehouseAndStock;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Infrastructure.Persistence.Interceptors;

/// <summary>
/// Notes every saved change of a stock balance, so the minimum levels can be checked when the request is
/// over without each stock operation having to remember to.
/// </summary>
public sealed class StockLevelChangeInterceptor : SaveChangesInterceptor
{
    private readonly StockLevelChangeQueue _queue;
    private List<StockLevelChange> _pending = new();

    public StockLevelChangeInterceptor(StockLevelChangeQueue queue)
    {
        _queue = queue;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Capture(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Capture(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Publish();
        return result;
    }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        Publish();
        return ValueTask.FromResult(result);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData) => _pending.Clear();

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        _pending.Clear();
        return Task.CompletedTask;
    }

    private void Capture(DbContext? context)
    {
        _pending = new List<StockLevelChange>();
        if (context is null)
            return;

        foreach (var entry in context.ChangeTracker.Entries<WarehouseStock>())
        {
            var delta = Delta(entry, nameof(WarehouseStock.Quantity));
            if (delta != 0)
                _pending.Add(new StockLevelChange(false, entry.Entity.StockItemId, entry.Entity.WarehouseId, delta));
        }

        foreach (var entry in context.ChangeTracker.Entries<StoreStockBalance>())
        {
            var delta = Delta(entry, nameof(StoreStockBalance.Quantity));
            if (delta != 0)
                _pending.Add(new StockLevelChange(true, entry.Entity.StoreProductId, entry.Entity.WarehouseId, delta));
        }
    }

    private static decimal Delta(EntityEntry entry, string quantity)
    {
        var property = entry.Property(quantity);
        return entry.State switch
        {
            EntityState.Added => (decimal)property.CurrentValue!,
            EntityState.Modified => (decimal)property.CurrentValue! - (decimal)property.OriginalValue!,
            EntityState.Deleted => -(decimal)property.OriginalValue!,
            _ => 0,
        };
    }

    private void Publish()
    {
        _queue.Add(_pending);
        _pending = new List<StockLevelChange>();
    }
}
