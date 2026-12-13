using Application.Common.Exceptions;
using Application.Common.Interfaces.Abstracts.Services;
using Infrastructure.Sync;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Infrastructure.Persistence.Interceptors;

/// <summary>Restaurant's server: holds <see cref="ICloudDataGuard.OwnColumnsOnly"/> at the moment of saving.</summary>
public class CloudOwnedColumnsInterceptor : SaveChangesInterceptor
{
    private readonly ICloudDataGuard _guard;

    public CloudOwnedColumnsInterceptor(ICloudDataGuard guard)
    {
        _guard = guard;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Check(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Check(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    private void Check(DbContext? context)
    {
        if (context is null || !_guard.OwnColumnsOnly)
            return;

        foreach (var entry in context.ChangeTracker.Entries())
        {
            var table = entry.Metadata.GetTableName();
            if (table is null || !SyncTableCatalog.CloudOwned.Contains(table) || entry.State == EntityState.Unchanged)
                continue;

            var kept = SyncTableCatalog.KeptColumns.GetValueOrDefault(table) ?? Array.Empty<string>();
            var allowed = entry.State == EntityState.Modified && entry.Properties.All(p =>
                Equals(p.OriginalValue, p.CurrentValue)
                || kept.Contains(p.Metadata.Name)
                || p.Metadata.Name is "LastModifiedAtUtc" or "LastModifiedByUserId");

            if (!allowed && entry.State != EntityState.Detached)
                throw new BadRequestException(
                    "Bu restoran buluda qoşulub: yeməyin yalnız printerini burada dəyişmək olar, qalanını buluddakı paneldən.");
        }
    }
}
