using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Infrastructure.Persistence.Context;
using Infrastructure.Sync;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Infrastructure.Persistence.Interceptors;

/// <summary>
/// Cloud: sales, shifts, stock and the like of a branch that runs its own server are written only there; here they
/// are read. (What that server sends is written with SQL and does not pass through here.)
/// </summary>
public class BranchOwnedDataInterceptor : SaveChangesInterceptor
{
    private readonly IDeploymentInfo _deployment;

    public BranchOwnedDataInterceptor(IDeploymentInfo deployment)
    {
        _deployment = deployment;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (!_deployment.IsLocal && eventData.Context is AppDbContext context)
            await CheckAsync(context, cancellationToken);

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static async Task CheckAsync(AppDbContext context, CancellationToken cancellationToken)
    {
        var restaurants = new HashSet<int>();
        var warehouses = new HashSet<int>();

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                continue;
            var table = entry.Metadata.GetTableName();
            // Traces of who did what are written wherever it was done.
            if (table is null or "AuditLogs" or "Notifications" || !SyncTableCatalog.BranchOwned.Contains(table))
                continue;

            if (Value(entry, "RestaurantId") is { } restaurant)
                restaurants.Add(restaurant);
            else if (Value(entry, "WarehouseId") is { } warehouse)
                warehouses.Add(warehouse);
        }

        if (warehouses.Count > 0)
        {
            var ofWarehouses = await context.Set<Domain.Entities.Warehouse>()
                .Where(x => warehouses.Contains(x.Id) && x.RestaurantId != null)
                .Select(x => x.RestaurantId!.Value)
                .ToListAsync(cancellationToken);
            restaurants.UnionWith(ofWarehouses);
        }

        if (restaurants.Count > 0 && await context.BranchServers.AnyAsync(
                x => x.IsActive && restaurants.Contains(x.RestaurantId), cancellationToken))
            throw new BadRequestException("Bu filial öz serverində işləyir: bu əməliyyat yalnız restoranda edilir.");
    }

    private static int? Value(EntityEntry entry, string name) =>
        entry.Metadata.FindProperty(name) is null ? null : entry.Property(name).CurrentValue as int?;
}
