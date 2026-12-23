using Application.Common.Interfaces;
using Domain.Common;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Infrastructure.Persistence.Interceptors;

/// <summary>
/// Cloud: a restaurant server may hold sales of a dish, a table or a customer that the cloud has not received yet.
/// Removing the row would leave those sales with nowhere to go, so for such a company it is only marked deleted.
/// </summary>
public class SoldDataDeletionInterceptor : SaveChangesInterceptor
{
    private readonly IDeploymentInfo _deployment;

    public SoldDataDeletionInterceptor(IDeploymentInfo deployment)
    {
        _deployment = deployment;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (!_deployment.IsLocal && eventData.Context is AppDbContext context)
            await MarkAsync(context, cancellationToken);

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static async Task MarkAsync(AppDbContext context, CancellationToken cancellationToken)
    {
        var removed = context.ChangeTracker.Entries()
            .Where(e => e.State == EntityState.Deleted && e.Entity is ISoftDeletable
                        && e.Metadata.FindProperty("CompanyId") is not null)
            .Select(e => (Entry: e, CompanyId: e.Property("CompanyId").OriginalValue as int?))
            .Where(x => x.CompanyId != null)
            .ToList();
        if (removed.Count == 0)
            return;

        var companies = removed.Select(x => x.CompanyId!.Value).Distinct().ToList();
        var withServer = await context.BranchServers
            .Where(x => x.IsActive && companies.Contains(x.CompanyId))
            .Select(x => x.CompanyId)
            .ToListAsync(cancellationToken);

        foreach (var (entry, companyId) in removed.Where(x => withServer.Contains(x.CompanyId!.Value)))
        {
            // Its own parts (a dish's variants, recipe and branches) stay with it: the old sales point at them too.
            KeepParts(context, entry);

            entry.State = EntityState.Unchanged;
            ((ISoftDeletable)entry.Entity).IsDeleted = true;
            entry.Property(nameof(ISoftDeletable.IsDeleted)).IsModified = true;
            if (entry.Metadata.FindProperty("IsActive") is not null)
                entry.Property("IsActive").CurrentValue = false;
        }
    }

    private static void KeepParts(AppDbContext context, EntityEntry owner)
    {
        var parts = context.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Deleted or EntityState.Modified && !ReferenceEquals(e.Entity, owner.Entity))
            .ToList();
        foreach (var part in parts)
        {
            foreach (var link in part.Metadata.GetForeignKeys()
                         .Where(f => f.PrincipalEntityType == owner.Metadata))
            {
                var points = link.Properties.Select(p => part.Property(p.Name).OriginalValue)
                    .SequenceEqual(link.PrincipalKey.Properties.Select(p => owner.Property(p.Name).OriginalValue));
                if (!points)
                    continue;

                // Gone together with the owner, or cut loose from it: put back as it was.
                part.CurrentValues.SetValues(part.OriginalValues);
                part.State = EntityState.Unchanged;
                break;
            }
        }
    }
}
