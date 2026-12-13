using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Infrastructure.Persistence.Interceptors;

/// <summary>
/// Cloud: a restaurant server may hold sales of a dish, a discount or a customer that the cloud has not received yet.
/// Deleting it would leave those sales with nowhere to go, so for such a company it is switched off, not deleted.
/// </summary>
public class SoldDataDeletionInterceptor : SaveChangesInterceptor
{
    private static readonly HashSet<string> Tables = new(StringComparer.Ordinal)
    {
        "MenuItems", "Discounts", "Counterparties", "RestaurantTables", "StockItems", "Warehouses",
        "CashExpenseCategories",
    };

    private readonly IDeploymentInfo _deployment;

    public SoldDataDeletionInterceptor(IDeploymentInfo deployment)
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
        var companies = context.ChangeTracker.Entries()
            .Where(e => e.State == EntityState.Deleted && Tables.Contains(e.Metadata.GetTableName() ?? "")
                        && e.Metadata.FindProperty("CompanyId") is not null)
            .Select(e => e.Property("CompanyId").OriginalValue as int?)
            .Where(x => x != null)
            .Select(x => x!.Value)
            .Distinct()
            .ToList();

        if (companies.Count > 0 && await context.BranchServers.AnyAsync(
                x => x.IsActive && companies.Contains(x.CompanyId), cancellationToken))
            throw new BadRequestException(
                "Bu şirkətdə restoran serveri işləyir: satışlarda qala biləcəyi üçün silmək olmur, deaktiv edin.");
    }
}
