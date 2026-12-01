using Application.QrMenu.Dtos.Response;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Repositories;

public class QrMenuRepository : IQrMenuRepository
{
    private readonly AppDbContext _context;

    public QrMenuRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<PublicMenuSnapshot?> GetSnapshotAsync(int restaurantId, CancellationToken cancellationToken)
        => _context.PublicMenuSnapshots.FirstOrDefaultAsync(x => x.RestaurantId == restaurantId, cancellationToken);

    public async Task AddSnapshotAsync(PublicMenuSnapshot snapshot, CancellationToken cancellationToken)
        => await _context.PublicMenuSnapshots.AddAsync(snapshot, cancellationToken);

    public Task<List<RestaurantTable>> GetQrTablesAsync(int companyId, int restaurantId, CancellationToken cancellationToken)
        => _context.RestaurantTables
            .Include(x => x.Section)
            .Where(x => x.CompanyId == companyId
                && x.RestaurantId == restaurantId
                && x.IsActive
                && x.Type != RestaurantTableType.Delivery
                && x.Type != RestaurantTableType.TakeAway)
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);

    public Task<RestaurantTable?> FindTableByTokenAsync(int restaurantId, string token, CancellationToken cancellationToken)
        => _context.RestaurantTables
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.RestaurantId == restaurantId && x.IsActive && x.QrToken == token, cancellationToken);

    public async Task AddScanAsync(Domain.Entities.QrMenuScan scan, CancellationToken cancellationToken)
    {
        await _context.QrMenuScans.AddAsync(scan, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<Dictionary<int, int>> CountScansByTableAsync(
        int restaurantId, DateTime fromUtc, CancellationToken cancellationToken)
        => await _context.QrMenuScans.AsNoTracking()
            .Where(s => s.RestaurantId == restaurantId && s.TableId != null && s.ScannedAtUtc >= fromUtc)
            .GroupBy(s => s.TableId!.Value)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken)
        => _context.SaveChangesAsync(cancellationToken);

    public async Task<QrMenuCards> GetCardsAsync(int companyId, DateTime monthFromUtc, CancellationToken ct)
        => new(
            await _context.PublicMenuSnapshots.CountAsync(s => s.Restaurant.CompanyId == companyId, ct),
            await _context.QrMenuScans.CountAsync(s => s.Restaurant.CompanyId == companyId && s.ScannedAtUtc >= monthFromUtc, ct),
            await _context.RestaurantTables.CountAsync(t => t.CompanyId == companyId && t.IsActive && t.QrToken != null, ct));
}
