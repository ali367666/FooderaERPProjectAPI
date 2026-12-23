using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Infrastructure.Persistence.Repositories;

public class CompanyRepository : ICompanyRepository
{
    private readonly AppDbContext _context;

    public CompanyRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<Company>> GetAllAsync(bool includeArchived, CancellationToken cancellationToken)
    {
        return await _context.Companies
            .AsNoTracking()
            .Where(x => x.CompanyCode != Domain.Constants.PlatformCompany.Code)
            .Where(x => includeArchived || !x.IsArchived)
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<Dictionary<int, Application.Company.Dtos.Responce.CompanyStatsRow>> GetStatsAsync(
        IReadOnlyCollection<int> companyIds, CancellationToken cancellationToken)
    {
        var ids = companyIds.ToList();
        var since = DateTime.UtcNow.AddDays(-30);

        var restaurants = await _context.Restaurants.AsNoTracking().Where(x => ids.Contains(x.CompanyId))
            .GroupBy(x => x.CompanyId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, cancellationToken);
        var users = await _context.Users.AsNoTracking().Where(x => ids.Contains(x.CompanyId))
            .GroupBy(x => x.CompanyId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, cancellationToken);
        var employees = await _context.Employees.AsNoTracking().Where(x => ids.Contains(x.CompanyId))
            .GroupBy(x => x.CompanyId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, cancellationToken);
        var warehouses = await _context.Warehouses.AsNoTracking().Where(x => ids.Contains(x.CompanyId) && !x.IsDeleted)
            .GroupBy(x => x.CompanyId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, cancellationToken);

        var orders = await _context.Orders.AsNoTracking().Where(x => ids.Contains(x.CompanyId) && x.IsPaid && x.PaidAt >= since)
            .GroupBy(x => x.CompanyId)
            .Select(g => new { g.Key, N = g.Count(), Sum = g.Sum(o => o.TotalAmount), Last = g.Max(o => o.PaidAt) })
            .ToDictionaryAsync(x => x.Key, cancellationToken);
        var sales = await _context.StoreSales.AsNoTracking()
            .Where(x => ids.Contains(x.CompanyId) && x.Status == Domain.Enums.StoreSaleStatus.Completed && x.CreatedAtUtc >= since)
            .GroupBy(x => x.CompanyId)
            .Select(g => new { g.Key, N = g.Count(), Sum = g.Sum(o => o.Total), Last = g.Max(o => o.CreatedAtUtc) })
            .ToDictionaryAsync(x => x.Key, cancellationToken);
        var licenses = await _context.CompanyLicenses.AsNoTracking().Where(x => ids.Contains(x.CompanyId)).ToListAsync(cancellationToken);

        var result = new Dictionary<int, Application.Company.Dtos.Responce.CompanyStatsRow>();
        foreach (var id in ids)
        {
            orders.TryGetValue(id, out var o);
            sales.TryGetValue(id, out var s);
            var license = licenses.FirstOrDefault(x => x.CompanyId == id);
            result[id] = new Application.Company.Dtos.Responce.CompanyStatsRow
            {
                RestaurantCount = restaurants.GetValueOrDefault(id),
                UserCount = users.GetValueOrDefault(id),
                EmployeeCount = employees.GetValueOrDefault(id),
                WarehouseCount = warehouses.GetValueOrDefault(id),
                Sales30Days = (o?.N ?? 0) + (s?.N ?? 0),
                Revenue30Days = (o?.Sum ?? 0m) + (s?.Sum ?? 0m),
                LastSaleAtUtc = new[] { o?.Last, s?.Last }.Max(),
                LicenseExpiresAtUtc = license?.ReminderExpiresAtUtc,
            };
        }
        return result;
    }

    public async Task<Company?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        return await _context.Companies
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<Company?> GetByCompanyCodeAsync(string companyCode, CancellationToken cancellationToken)
    {
        return await _context.Companies
            .AsNoTracking()
            .Include(x => x.Restaurants)
            .FirstOrDefaultAsync(x => x.CompanyCode == companyCode, cancellationToken);
    }

    public async Task<bool> AnyAsync(Expression<Func<Company, bool>> predicate, CancellationToken cancellationToken)
    {
        return await _context.Companies.AnyAsync(predicate, cancellationToken);
    }

    public async Task AddAsync(Company company, CancellationToken cancellationToken)
    {
        await _context.Companies.AddAsync(company, cancellationToken);
    }

    public void Update(Company company)
    {
        _context.Companies.Update(company);
    }

    public void Delete(Company company)
    {
        _context.Companies.Remove(company);
    }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        return _context.SaveChangesAsync(cancellationToken);
    }

    
    public async Task<bool> TenantExistsAsync(int id, CancellationToken cancellationToken)
    {
        return await _context.Companies
            .AnyAsync(x => x.Id == id && x.CompanyCode != Domain.Constants.PlatformCompany.Code, cancellationToken);
    }

    public async Task<bool> ExistsAsync(int id, CancellationToken cancellationToken)
    {
        return await _context.Companies
        .AnyAsync(x => x.Id == id, cancellationToken);
    }
}