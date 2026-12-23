using Application.RestaurantTables.Dtos.Response;
using Domain.Enums;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.RestaurantTables;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Repositories;

public class RestaurantTableRepository : IRestaurantTableRepository
{
    private readonly AppDbContext _context;

    public RestaurantTableRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(RestaurantTable table, CancellationToken cancellationToken)
    {
        await _context.RestaurantTables.AddAsync(table, cancellationToken);
    }

    public async Task<RestaurantTable?> GetByIdAsync(int id, int companyId, CancellationToken cancellationToken)
    {
        return await _context.RestaurantTables
            .Include(x => x.Restaurant)
            .Include(x => x.Section)
            .FirstOrDefaultAsync(x => x.Id == id && x.CompanyId == companyId, cancellationToken);
    }

    public async Task<List<RestaurantTable>> GetAllAsync(int companyId, CancellationToken cancellationToken)
    {
        var tables = await _context.RestaurantTables
            .Include(x => x.Restaurant)
            .Where(x => x.CompanyId == companyId && !x.IsDeleted)
            .ToListAsync(cancellationToken);
        return tables
            .OrderBy(x => x.RestaurantId)
            .ThenBy(x => x.Name, NaturalNameComparer.Instance)
            .ToList();
    }

    public async Task<List<RestaurantTable>> GetAllByRestaurantAsync(int companyId, int restaurantId, CancellationToken cancellationToken)
    {
        var tables = await _context.RestaurantTables
            .Include(x => x.Restaurant)
            .Where(x => x.CompanyId == companyId && !x.IsDeleted && x.RestaurantId == restaurantId)
            .ToListAsync(cancellationToken);
        return tables.OrderBy(x => x.Name, NaturalNameComparer.Instance).ToList();
    }

    public async Task<RestaurantTable?> GetVirtualAsync(
        int companyId, int restaurantId, Domain.Enums.RestaurantTableType type, string name, CancellationToken cancellationToken)
    {
        return await _context.RestaurantTables
            .Include(x => x.Restaurant)
            .Where(x => x.CompanyId == companyId && !x.IsDeleted && x.RestaurantId == restaurantId && x.Type == type && x.Name.ToLower() == name.ToLower())
            .OrderBy(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<RestaurantTable>> GetForSearchAsync(int companyId, int? restaurantId, CancellationToken cancellationToken)
    {
        return await _context.RestaurantTables
            .AsNoTracking()
            .Include(x => x.Section)
            .Where(x => x.CompanyId == companyId && !x.IsDeleted && (restaurantId == null || x.RestaurantId == restaurantId))
            .ToListAsync(cancellationToken);
    }

    public async Task<int?> GetRestaurantCompanyIdAsync(int restaurantId, CancellationToken cancellationToken)
    {
        return await _context.Restaurants
            .Where(x => x.Id == restaurantId)
            .Select(x => (int?)x.CompanyId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> RestaurantExistsAsync(int companyId, int restaurantId, CancellationToken cancellationToken)
    {
        return await _context.Restaurants
            .AnyAsync(x => x.CompanyId == companyId && x.Id == restaurantId, cancellationToken);
    }

    public async Task<bool> ExistsByNameAsync(int companyId, int restaurantId, int? sectionId, string name, CancellationToken cancellationToken)
    {
        return await _context.RestaurantTables
            .AnyAsync(x =>
                x.CompanyId == companyId && !x.IsDeleted &&
                x.RestaurantId == restaurantId &&
                x.SectionId == sectionId &&
                x.Name.ToLower() == name.ToLower(),
                cancellationToken);
    }

    public async Task<bool> ExistsByNameAsync(int companyId, int restaurantId, int? sectionId, int excludeId, string name, CancellationToken cancellationToken)
    {
        return await _context.RestaurantTables
            .AnyAsync(x =>
                x.CompanyId == companyId && !x.IsDeleted &&
                x.RestaurantId == restaurantId &&
                x.SectionId == sectionId &&
                x.Id != excludeId &&
                x.Name.ToLower() == name.ToLower(),
                cancellationToken);
    }

    public void Update(RestaurantTable table)
    {
        _context.RestaurantTables.Update(table);
    }

    public void Delete(RestaurantTable table)
    {
        _context.RestaurantTables.Remove(table);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        return _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<TableCards> GetCardsAsync(int companyId, int? restaurantId, RestaurantTableType? type, CancellationToken ct)
    {
        var tables = await _context.RestaurantTables.AsNoTracking()
            .Where(t => t.CompanyId == companyId && t.IsActive
                && (restaurantId == null || t.RestaurantId == restaurantId)
                && (type != null ? t.Type == type : t.Type == RestaurantTableType.Masa || t.Type == RestaurantTableType.Kabinet))
            .Select(t => new { t.Id, t.Capacity, t.HourlyRate })
            .ToListAsync(ct);
        var ids = tables.Select(t => t.Id).ToList();
        var open = await _context.Orders.AsNoTracking()
            .Where(o => o.CompanyId == companyId && ids.Contains(o.TableId) && !o.IsPaid
                && o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.Paid && o.Status != OrderStatus.Draft)
            .SumAsync(o => o.TotalAmount + (o.ServiceChargeAmount ?? 0) + (o.TableRentalAmount ?? 0), ct);
        // Taken = has an open bill (a banquet bill takes each of its tables).
        var taken = (await _context.Orders.AsNoTracking()
                .Where(o => o.CompanyId == companyId && o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.Paid
                    && (ids.Contains(o.TableId) || o.BanquetTables.Any(b => ids.Contains(b.TableId))))
                .Select(o => new { o.TableId, Banquet = o.BanquetTables.Select(b => b.TableId).ToList() })
                .ToListAsync(ct))
            .SelectMany(o => o.Banquet.Append(o.TableId))
            .ToHashSet();
        var rates = tables.Where(t => t.HourlyRate > 0).Select(t => t.HourlyRate!.Value).ToList();

        return new TableCards(
            tables.Count,
            tables.Count(t => !taken.Contains(t.Id)),
            tables.Count(t => taken.Contains(t.Id)),
            tables.Sum(t => t.Capacity),
            open,
            rates.Count == 0 ? 0 : Math.Round(rates.Average(), 2, MidpointRounding.AwayFromZero));
    }
}