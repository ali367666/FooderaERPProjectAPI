using Application.Warehouse.Dtos.Response;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Repositories;

public class WarehouseRepository : IWarehouseRepository
{
    private readonly AppDbContext _context;

    public WarehouseRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<Warehouse?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        return await _context.Warehouses
            .Include(x => x.Restaurant)
            .Include(x => x.DriverUser)
            .Include(x => x.ResponsibleEmployee)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<Warehouse?> GetByIdWithResponsibleAsync(int id, int companyId, CancellationToken cancellationToken)
    {
        return await _context.Warehouses
            .Include(x => x.Restaurant)
            .Include(x => x.DriverUser)
            .Include(x => x.ResponsibleEmployee)
            .FirstOrDefaultAsync(x => x.Id == id && x.CompanyId == companyId, cancellationToken);
    }

    public async Task<List<Warehouse>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await _context.Warehouses
            .Include(x => x.Restaurant)
            .Include(x => x.DriverUser)
            .Include(x => x.ResponsibleEmployee)
            .Where(x => !x.IsDeleted)
            .AsNoTracking()
            .OrderByDescending(x => x.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Warehouse>> GetByCompanyIdAsync(int companyId, CancellationToken cancellationToken)
    {
        return await _context.Warehouses
            .Include(x => x.Restaurant)
            .Include(x => x.DriverUser)
            .Include(x => x.ResponsibleEmployee)
            .Where(x => x.CompanyId == companyId && !x.IsDeleted)
            .AsNoTracking()
            .OrderByDescending(x => x.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Warehouse>> GetByCompanyIdWithResponsibleAsync(int companyId, CancellationToken cancellationToken)
    {
        return await _context.Warehouses
            .Include(x => x.Restaurant)
            .Include(x => x.DriverUser)
            .Include(x => x.ResponsibleEmployee)
            .Where(x => x.CompanyId == companyId && !x.IsDeleted)
            .AsNoTracking()
            .OrderByDescending(x => x.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Warehouse>> GetByRestaurantIdAsync(int restaurantId, CancellationToken cancellationToken)
    {
        return await _context.Warehouses
            .Include(x => x.Restaurant)
            .Include(x => x.DriverUser)
            .Include(x => x.ResponsibleEmployee)
            .Where(x => x.RestaurantId == restaurantId && !x.IsDeleted)
            .AsNoTracking()
            .OrderByDescending(x => x.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Warehouse>> GetByDriverUserIdAsync(int driverUserId, CancellationToken cancellationToken)
    {
        return await _context.Warehouses
            .Include(x => x.Restaurant)
            .Include(x => x.DriverUser)
            .Include(x => x.ResponsibleEmployee)
            .Where(x => x.DriverUserId == driverUserId && !x.IsDeleted)
            .AsNoTracking()
            .OrderByDescending(x => x.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsAsync(int id, CancellationToken cancellationToken)
    {
        return await _context.Warehouses
            .AnyAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<bool> ExistsByNameAsync(string name, int companyId, CancellationToken cancellationToken)
    {
        var normalizedName = name.Trim().ToLower();

        return await _context.Warehouses
            .AnyAsync(x =>
                x.CompanyId == companyId && !x.IsDeleted &&
                x.Name.ToLower() == normalizedName,
                cancellationToken);
    }

    public async Task<bool> ExistsByNameAsync(string name, int companyId, int excludeId, CancellationToken cancellationToken)
    {
        var normalizedName = name.Trim().ToLower();

        return await _context.Warehouses
            .AnyAsync(x =>
                x.CompanyId == companyId && !x.IsDeleted &&
                x.Id != excludeId &&
                x.Name.ToLower() == normalizedName,
                cancellationToken);
    }

    public async Task AddAsync(Warehouse warehouse, CancellationToken cancellationToken)
    {
        await _context.Warehouses.AddAsync(warehouse, cancellationToken);
    }

    public void Update(Warehouse warehouse)
    {
        _context.Warehouses.Update(warehouse);
    }

    public Task UpdateAsync(Warehouse warehouse, CancellationToken cancellationToken)
    {
        _context.Warehouses.Update(warehouse);
        return Task.CompletedTask;
    }

    public void Delete(Warehouse warehouse)
    {
        _context.Warehouses.Remove(warehouse);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<Warehouse>> SearchAsync(
        int companyId,
        string? search,
        CancellationToken cancellationToken)
    {
        var query = _context.Warehouses
            .Include(x => x.Restaurant)
            .Include(x => x.DriverUser)
            .Include(x => x.ResponsibleEmployee)
            .Where(x => x.CompanyId == companyId && !x.IsDeleted)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim().ToLower();

            query = query.Where(x =>
                x.Name.ToLower().Contains(search) ||
                x.Id.ToString().Contains(search));
        }

        return await query
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<WarehouseCards> GetCardsAsync(int companyId, CancellationToken ct)
    {
        var rows = await _context.Warehouses.AsNoTracking()
            .Where(w => w.CompanyId == companyId && !w.IsDeleted)
            .Select(w => w.IsActive)
            .ToListAsync(ct);
        return new WarehouseCards(rows.Count, rows.Count(active => active));
    }
}