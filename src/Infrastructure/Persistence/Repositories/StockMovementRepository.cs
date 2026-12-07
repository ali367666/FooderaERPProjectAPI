using Application.StockMovements.Dtos.Response;
using Domain.Enums;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.WarehouseAndStock;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Repositories;

public class StockMovementRepository : IStockMovementRepository
{
    private readonly AppDbContext _context;

    public StockMovementRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(StockMovement stockMovement, CancellationToken cancellationToken)
    {
        await _context.StockMovements.AddAsync(stockMovement, cancellationToken);
    }

    public async Task AddRangeAsync(IEnumerable<StockMovement> stockMovements, CancellationToken cancellationToken)
    {
        await _context.StockMovements.AddRangeAsync(stockMovements, cancellationToken);
    }

    private IQueryable<StockMovement> Filtered(int? companyId, string? search, DateTime? fromUtc, DateTime? toUtc = null)
    {
        var query = _context.StockMovements
            .AsNoTracking()
            .Where(x => companyId == null || x.CompanyId == companyId);

        if (fromUtc is { } from)
            query = query.Where(x => x.MovementDate >= from);

        if (toUtc is { } to)
            query = query.Where(x => x.MovementDate <= to);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(x =>
                (x.SourceDocumentNo != null && x.SourceDocumentNo.ToLower().Contains(s)) ||
                x.StockItem.Name.ToLower().Contains(s) ||
                x.Warehouse.Name.ToLower().Contains(s) ||
                (x.FromWarehouse != null && x.FromWarehouse.Name.ToLower().Contains(s)) ||
                (x.ToWarehouse != null && x.ToWarehouse.Name.ToLower().Contains(s)) ||
                (x.Note != null && x.Note.ToLower().Contains(s)));
        }

        return query;
    }

    private static IQueryable<StockMovement> WithNames(IQueryable<StockMovement> query)
        => query
            .Include(x => x.StockItem)
            .Include(x => x.Warehouse)
            .Include(x => x.FromWarehouse)
            .Include(x => x.ToWarehouse)
            .OrderByDescending(x => x.MovementDate)
            .ThenByDescending(x => x.Id);

    public async Task<List<StockMovement>> SearchByCompanyAsync(
        int companyId,
        string? search,
        DateTime? fromUtc,
        CancellationToken cancellationToken)
        => await WithNames(Filtered(companyId, search, fromUtc)).ToListAsync(cancellationToken);

    public async Task<(List<StockMovement> Items, int Total)> SearchPageAsync(
        int? companyId, string? search, DateTime? fromUtc, DateTime? toUtc, int skip, int take, CancellationToken cancellationToken)
    {
        var filtered = Filtered(companyId, search, fromUtc, toUtc);
        var total = await filtered.CountAsync(cancellationToken);
        var items = await WithNames(filtered).Skip(skip).Take(take).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<decimal> GetStockBalanceAsync(int warehouseId, int stockItemId, CancellationToken cancellationToken)
    {
        var row = await _context.WarehouseStocks
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.WarehouseId == warehouseId && x.StockItemId == stockItemId,
                cancellationToken);

        return row?.Quantity ?? 0;
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<StockMovementCards> GetCardsAsync(
        int companyId, DateTime? fromUtc, DateTime? toUtcExclusive, DateTime todayFromUtc, CancellationToken ct)
    {
        var all = _context.StockMovements.AsNoTracking().Where(m => m.CompanyId == companyId);
        var period = all.Where(m => (fromUtc == null || m.MovementDate >= fromUtc)
            && (toUtcExclusive == null || m.MovementDate < toUtcExclusive));
        var byType = await period
            .GroupBy(m => m.Type)
            .Select(g => new { g.Key, Count = g.Count(), Quantity = g.Sum(m => m.Quantity) })
            .ToListAsync(ct);

        return new StockMovementCards(
            byType.Where(t => t.Key is StockMovementType.PurchaseIn or StockMovementType.StockEntryIn or StockMovementType.ManualIn)
                .Sum(t => t.Quantity),
            // A transfer is written as a pair (out of one warehouse, into the other): counted once.
            byType.Where(t => t.Key == StockMovementType.TransferOut).Sum(t => t.Count),
            byType.Where(t => t.Key == StockMovementType.WriteOffOut).Sum(t => Math.Abs(t.Quantity)),
            await all.CountAsync(m => m.MovementDate >= todayFromUtc, ct));
    }
}