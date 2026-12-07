using Domain.Entities.StoreMode;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Tests;

/// <summary>
/// The one place that makes the test database behave like the real one where EF InMemory cannot: it does not generate row versions,
/// so new stock balances get one here. Tests must not set <c>RowVersion</c> themselves. When the database moves from SQL Server to
/// PostgreSQL (row version becomes <c>xmin</c>), this class is the only test code that needs to change.
/// </summary>
public sealed class InMemoryAppDbContext : AppDbContext
{
    public InMemoryAppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        GiveRowVersions();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        GiveRowVersions();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void GiveRowVersions()
    {
        foreach (var e in ChangeTracker.Entries<StoreStockBalance>().Where(e => e.State == EntityState.Added && e.Entity.RowVersion is null))
            e.Entity.RowVersion = new byte[8];
    }
}
