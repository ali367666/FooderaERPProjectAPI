using Application.StockItem.Dtos.Response;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StockItem.Dtos.Request;
using Domain.Entities.WarehouseAndStock;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Repositories;

public class StockItemRepository : IStockItemRepository
{
    private readonly AppDbContext _context;

    public StockItemRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<StockItem?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        return await _context.StockItems
            .Include(x => x.Category)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<List<StockItem>> GetByCompanyIdAsync(int companyId, CancellationToken cancellationToken)
    {
        return await _context.StockItems
            .Include(x => x.Category)
            .Where(x => x.CompanyId == companyId && !x.IsDeleted)
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<StockItem>> GetAllAsync(GetAllStockItemsRequest request, CancellationToken cancellationToken)
    {
        var query = _context.StockItems
            .Include(x => x.Category)
            .Where(x => !x.IsDeleted)
            .AsQueryable();

        if (request.CompanyId.HasValue)
            query = query.Where(x => x.CompanyId == request.CompanyId.Value);

        if (request.Id.HasValue)
            query = query.Where(x => x.Id == request.Id.Value);

        if (!string.IsNullOrWhiteSpace(request.Name))
            query = query.Where(x => x.Name.Contains(request.Name));

        if (!string.IsNullOrWhiteSpace(request.Barcode))
            query = query.Where(x => x.Barcode != null && x.Barcode.Contains(request.Barcode));

        if (request.CategoryId.HasValue)
            query = query.Where(x => x.CategoryId == request.CategoryId.Value);

        if (request.Type.HasValue)
            query = query.Where(x => x.Type == request.Type.Value);

        return await query
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(StockItem stockItem, CancellationToken cancellationToken)
    {
        await _context.StockItems.AddAsync(stockItem, cancellationToken);
    }

    public void Update(StockItem stockItem)
    {
        _context.StockItems.Update(stockItem);
    }

    public void Delete(StockItem stockItem)
    {
        _context.StockItems.Remove(stockItem);
    }

    public async Task<bool> ExistsAsync(int id, CancellationToken cancellationToken)
    {
        return await _context.StockItems.AnyAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<bool> IsInUseAsync(int stockItemId, CancellationToken cancellationToken)
    {
        return await _context.StockMovements.AnyAsync(x => x.StockItemId == stockItemId, cancellationToken)
            || await _context.WarehouseStocks.AnyAsync(x => x.StockItemId == stockItemId, cancellationToken)
            || await _context.WarehouseStockLines.AnyAsync(x => x.StockItemId == stockItemId, cancellationToken)
            || await _context.MenuItemRecipeLines.AnyAsync(x => x.StockItemId == stockItemId, cancellationToken)
            || await _context.StockPurchaseLines.AnyAsync(x => x.StockItemId == stockItemId, cancellationToken)
            || await _context.StockPurchaseReturnLines.AnyAsync(x => x.StockItemId == stockItemId, cancellationToken)
            || await _context.StockRequestLines.AnyAsync(x => x.StockItemId == stockItemId, cancellationToken)
            || await _context.StockWriteOffs.AnyAsync(x => x.StockItemId == stockItemId, cancellationToken)
            || await _context.MenuItems.AnyAsync(x => x.StockItemId == stockItemId && !x.IsDeleted, cancellationToken);
    }

    public async Task<bool> BarcodeExistsAsync(string barcode, int companyId, CancellationToken cancellationToken)
    {
        return await _context.StockItems.AnyAsync(
            x => x.Barcode == barcode && x.CompanyId == companyId && !x.IsDeleted,
            cancellationToken);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<StockItemCards> GetCardsAsync(int companyId, CancellationToken ct)
    {
        var rows = await _context.StockItems.AsNoTracking()
            .Where(i => i.CompanyId == companyId && !i.IsDeleted)
            .Select(i => new { i.IsActive, i.Unit, i.MinimumStock, Quantity = i.WarehouseStocks.Sum(s => s.Quantity) })
            .ToListAsync(ct);
        return new StockItemCards(
            rows.Count,
            rows.Count(i => i.IsActive),
            rows.Count(i => i.IsActive && i.MinimumStock > 0 && i.Quantity < i.MinimumStock),
            rows.Select(i => i.Unit).Distinct().Count());
    }

    public async Task<Dictionary<int, (decimal UnitCostAzn, decimal MinimumStock)>> GetFiguresAsync(
        IReadOnlyCollection<int> stockItemIds, CancellationToken ct)
        => (await _context.StockItems.AsNoTracking()
                .Where(i => stockItemIds.Contains(i.Id))
                .Select(i => new { i.Id, Cost = i.AverageCostAzn ?? i.LastPurchasePriceAzn ?? 0, i.MinimumStock })
                .ToListAsync(ct))
            .ToDictionary(i => i.Id, i => (i.Cost, i.MinimumStock));

    public async Task<Dictionary<int, decimal>> GetStockQuantitiesAsync(IReadOnlyCollection<int> stockItemIds, CancellationToken ct)
        => await _context.WarehouseStocks.AsNoTracking()
            .Where(s => stockItemIds.Contains(s.StockItemId))
            .GroupBy(s => s.StockItemId)
            .Select(g => new { g.Key, Quantity = g.Sum(s => s.Quantity) })
            .ToDictionaryAsync(x => x.Key, x => x.Quantity, ct);
}