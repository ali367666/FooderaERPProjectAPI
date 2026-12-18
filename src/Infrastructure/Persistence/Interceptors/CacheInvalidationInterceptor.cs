using Application.Common.Interfaces.Abstracts.Services;
using Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Infrastructure.Persistence.Interceptors;

/// <summary>
/// After a successful save, tells the query cache which entity types changed for which company, so every cached answer made from
/// them is dropped. It watches the save itself rather than the handlers, so no way of writing can forget it.
/// Bulk statements that bypass the change tracker (ExecuteUpdate, raw SQL) must call <see cref="IQueryCache.InvalidateAsync"/> themselves.
/// </summary>
public sealed class CacheInvalidationInterceptor : SaveChangesInterceptor
{
    private readonly IQueryCache _cache;
    private List<(int CompanyId, string Tag)> _pending = new();

    public CacheInvalidationInterceptor(IQueryCache cache)
    {
        _cache = cache;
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
        Publish().GetAwaiter().GetResult();
        return result;
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        await Publish();
        return result;
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData) => _pending = new();

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        _pending = new();
        return Task.CompletedTask;
    }

    private void Capture(DbContext? context)
    {
        // Added to what is already waiting, never replacing it: a save can start another save before it finishes (the audit
        // interceptor writes its rows that way), and that inner save must not make the outer one's changes be forgotten.
        if (context is null)
            return;

        var cutoff = DateTime.UtcNow - Infrastructure.Persistence.Repositories.SalesReports.SalesFactsProvider.Grace;
        var entries = context.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();

        foreach (var entry in entries)
        {
            // A company's own row belongs to that company (its name is shown in other answers).
            if (entry.Entity is Domain.Entities.Company company)
            {
                _pending.Add((company.Id, nameof(Domain.Entities.Company)));
                continue;
            }

            // A branch's own settings carry no company; the company is that of the branch.
            if (entry.Entity is Domain.Entities.RestaurantSettings branchSettings)
            {
                var owner = context.Set<Domain.Entities.Restaurant>().AsNoTracking()
                    .Where(r => r.Id == branchSettings.RestaurantId).Select(r => (int?)r.CompanyId).FirstOrDefault();
                if (owner is { } ownerId)
                    _pending.Add((ownerId, nameof(Domain.Entities.RestaurantSettings)));
                continue;
            }

            var companyProperty = entry.Metadata.FindProperty("CompanyId");
            if (companyProperty is null || companyProperty.ClrType != typeof(int))
                continue;

            var companyId = (int)(entry.Property("CompanyId").CurrentValue ?? 0);
            _pending.Add((companyId, entry.Metadata.ClrType.Name));

            if (TouchesReportedPast(context, entry, cutoff))
                _pending.Add((companyId, Infrastructure.Persistence.Repositories.SalesReports.SalesFactsProvider.PastTag));
        }
    }

    /// <summary>
    /// Whether this change alters something the sales report has already counted on a finished day. Finished days are kept by the
    /// report, so such a change must make them be read again. New sales of today never do.
    /// </summary>
    private static bool TouchesReportedPast(DbContext context, Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry, DateTime cutoff)
    {
        bool Old(DateTime? date) => date is { } d && d < cutoff;

        DateTime? Before(string property) => entry.State == EntityState.Added ? null : entry.OriginalValues[property] as DateTime?;
        DateTime? After(string property) => entry.State == EntityState.Deleted ? null : entry.CurrentValues[property] as DateTime?;

        switch (entry.Entity)
        {
            case Domain.Entities.Order:
                return Old(Before(nameof(Domain.Entities.Order.PaidAt))) || Old(After(nameof(Domain.Entities.Order.PaidAt)));

            case Domain.Entities.OrderLine or Domain.Entities.OrderPayment:
            {
                var orderId = (int)(entry.CurrentValues["OrderId"] ?? 0);
                if (orderId == 0)
                    return false;

                // The order is usually in the same save; when it is not, ask the database for its payment time.
                var tracked = context.ChangeTracker.Entries<Domain.Entities.Order>().FirstOrDefault(e => e.Entity.Id == orderId);
                if (tracked is not null)
                {
                    var original = tracked.State == EntityState.Added ? null : tracked.OriginalValues[nameof(Domain.Entities.Order.PaidAt)] as DateTime?;
                    return Old(original) || Old(tracked.Entity.PaidAt);
                }

                var paidAt = context.Set<Domain.Entities.Order>().AsNoTracking().Where(o => o.Id == orderId).Select(o => o.PaidAt).FirstOrDefault();
                return Old(paidAt);
            }

            case Domain.Entities.OrderCancellation:
                return Old(Before(nameof(Domain.Entities.OrderCancellation.CreatedAtUtc))) || Old(After(nameof(Domain.Entities.OrderCancellation.CreatedAtUtc)));

            case Domain.Entities.SaleReturn:
                return Old(Before(nameof(Domain.Entities.SaleReturn.CreatedAtUtc))) || Old(After(nameof(Domain.Entities.SaleReturn.CreatedAtUtc)));

            case Domain.Entities.SaleReturnLine:
            {
                var returnId = (int)(entry.CurrentValues["SaleReturnId"] ?? 0);
                if (returnId == 0)
                    return false;

                var tracked = context.ChangeTracker.Entries<Domain.Entities.SaleReturn>().FirstOrDefault(e => e.Entity.Id == returnId);
                if (tracked is not null)
                    return Old(tracked.Entity.CreatedAtUtc);

                var createdAt = context.Set<Domain.Entities.SaleReturn>().AsNoTracking().Where(r => r.Id == returnId).Select(r => (DateTime?)r.CreatedAtUtc).FirstOrDefault();
                return Old(createdAt);
            }

            // The day starts at another hour: every finished day is cut differently.
            case Domain.Entities.CompanySettings:
                return entry.State == EntityState.Modified && entry.Property(nameof(Domain.Entities.CompanySettings.OpeningTime)).IsModified;

            // The report counts a sale under the category its item has now; moving an item moves its past sales.
            case Domain.Entities.MenuItem:
                return entry.State == EntityState.Deleted
                    || (entry.State == EntityState.Modified && entry.Property(nameof(Domain.Entities.MenuItem.MenuCategoryId)).IsModified);

            default:
                return false;
        }
    }

    private async Task Publish()
    {
        var pending = _pending;
        _pending = new();

        // The cache never throws (it logs and carries on), and a save that already succeeded must not fail because of it.
        foreach (var company in pending.Where(p => p.CompanyId > 0).GroupBy(p => p.CompanyId))
            await _cache.InvalidateAsync(company.Key, company.Select(p => p.Tag).Distinct().ToList(), CancellationToken.None);
    }
}
