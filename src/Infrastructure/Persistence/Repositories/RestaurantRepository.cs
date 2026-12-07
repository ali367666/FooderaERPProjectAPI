using Application.Restaurant.Dtos.Response;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Infrastructure.Persistence.Repositories;

public class RestaurantRepository : IRestaurantRepository
{
    private readonly AppDbContext _context;

    public RestaurantRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task SetHeadOfficeAsync(int companyId, int restaurantId, CancellationToken cancellationToken)
    {
        await _context.Restaurants.IgnoreQueryFilters().Where(x => x.CompanyId == companyId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsHeadOffice, x => x.Id == restaurantId), cancellationToken);
    }

    public async Task<bool> IsInUseAsync(int restaurantId, CancellationToken cancellationToken)
    {
        return await _context.Orders.IgnoreQueryFilters().AnyAsync(x => x.RestaurantId == restaurantId, cancellationToken)
            || await _context.Employees.IgnoreQueryFilters().AnyAsync(x => x.RestaurantId == restaurantId, cancellationToken)
            || await _context.Users.IgnoreQueryFilters().AnyAsync(x => x.RestaurantId == restaurantId, cancellationToken)
            || await _context.Reservations.IgnoreQueryFilters().AnyAsync(x => x.RestaurantId == restaurantId, cancellationToken)
            || await _context.RestaurantTables.IgnoreQueryFilters().AnyAsync(x => x.RestaurantId == restaurantId, cancellationToken)
            || await _context.Warehouses.IgnoreQueryFilters().AnyAsync(x => x.RestaurantId == restaurantId, cancellationToken)
            || await _context.Shifts.IgnoreQueryFilters().AnyAsync(x => x.RestaurantId == restaurantId, cancellationToken)
            || await _context.CashMovements.IgnoreQueryFilters().AnyAsync(x => x.RestaurantId == restaurantId, cancellationToken)
            || await _context.FinanceEntries.IgnoreQueryFilters().AnyAsync(x => x.RestaurantId == restaurantId, cancellationToken)
            || await _context.SaleReturns.IgnoreQueryFilters().AnyAsync(x => x.RestaurantId == restaurantId, cancellationToken)
            || await _context.StoreSales.IgnoreQueryFilters().AnyAsync(x => x.RestaurantId == restaurantId, cancellationToken);
    }

    public async Task AddAsync(Restaurant restaurant, CancellationToken cancellationToken)
    {
        await _context.Restaurants.AddAsync(restaurant, cancellationToken);
    }

    public void Update(Restaurant restaurant)
    {
        _context.Restaurants.Update(restaurant);
    }

    public void Delete(Restaurant restaurant)
    {
        _context.Restaurants.Remove(restaurant);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<Restaurant?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        return await _context.Restaurants
            .Include(x => x.Company)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<List<Restaurant>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await _context.Restaurants
            .AsNoTracking()
            .Include(x => x.Company)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Restaurant>> GetByCompanyIdAsync(int companyId, CancellationToken cancellationToken)
    {
        return await _context.Restaurants
            .AsNoTracking()
            .Include(x => x.Company)
            .Where(x => x.CompanyId == companyId)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsAsync(int id, CancellationToken cancellationToken)
    {
        return await _context.Restaurants
            .AnyAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<bool> ExistsAsync(
        Expression<Func<Restaurant, bool>> predicate,
        CancellationToken cancellationToken)
    {
        return await _context.Restaurants
            .AnyAsync(predicate, cancellationToken);
    }

    public async Task<BranchCards> GetCardsAsync(int companyId, CancellationToken ct)
    {
        var branches = _context.Restaurants.AsNoTracking().Where(r => r.CompanyId == companyId);
        var views = await _context.QrMenuScans.CountAsync(s => s.Restaurant.CompanyId == companyId, ct);
        var settings = await _context.CompanySettings.AsNoTracking().FirstOrDefaultAsync(s => s.CompanyId == companyId, ct);

        return new BranchCards(
            await branches.CountAsync(ct),
            await branches.CountAsync(r => r.IsActive, ct),
            views,
            settings is null ? 0 : CountModules(settings));
    }

    /// <summary>The number of "Module..." switches that are on.</summary>
    private static int CountModules(object settings)
        => settings.GetType().GetProperties()
            .Count(p => p.PropertyType == typeof(bool) && p.Name.StartsWith("Module", StringComparison.Ordinal)
                && (bool)p.GetValue(settings)!);

    public async Task<Dictionary<int, (int Modules, int Views)>> GetBranchFiguresAsync(
        IReadOnlyCollection<int> restaurantIds, CancellationToken ct)
    {
        var branches = await _context.Restaurants.AsNoTracking()
            .Where(r => restaurantIds.Contains(r.Id))
            .Select(r => new { r.Id, r.CompanyId })
            .ToListAsync(ct);
        var companyIds = branches.Select(b => b.CompanyId).Distinct().ToList();
        var company = await _context.CompanySettings.AsNoTracking()
            .Where(s => companyIds.Contains(s.CompanyId))
            .ToListAsync(ct);
        var own = await _context.RestaurantSettings.AsNoTracking()
            .Where(s => restaurantIds.Contains(s.RestaurantId))
            .ToListAsync(ct);
        var views = await _context.QrMenuScans.AsNoTracking()
            .Where(s => restaurantIds.Contains(s.RestaurantId))
            .GroupBy(s => s.RestaurantId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        return branches.ToDictionary(b => b.Id, b =>
        {
            var shared = company.FirstOrDefault(s => s.CompanyId == b.CompanyId);
            // Only in a "complex" company does a branch choose its own modules.
            var branch = shared?.ModuleKompleks == true ? own.FirstOrDefault(s => s.RestaurantId == b.Id) : null;
            var modules = branch is not null ? CountModules(branch) : shared is null ? 0 : CountModules(shared);
            return (modules, views.GetValueOrDefault(b.Id));
        });
    }
}