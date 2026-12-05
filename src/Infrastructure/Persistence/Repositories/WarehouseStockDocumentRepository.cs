using Application.WarehouseStock.Dtos.Response;
using Domain.Enums;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.WarehouseAndStock;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Repositories;

public class WarehouseStockDocumentRepository : IWarehouseStockDocumentRepository
{
    private readonly AppDbContext _context;

    public WarehouseStockDocumentRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(WarehouseStockDocument document, CancellationToken cancellationToken)
    {
        await _context.WarehouseStockDocuments.AddAsync(document, cancellationToken);
    }

    public async Task<WarehouseStockDocument?> GetByIdWithLinesAsync(int id, CancellationToken cancellationToken)
    {
        return await _context.WarehouseStockDocuments
            .Include(x => x.Lines)
            .ThenInclude(l => l.StockItem)
            .Include(x => x.Warehouse)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    private IQueryable<WarehouseStockDocument> Filtered(
        int? companyId, string? search, int? warehouseId = null, DateTime? fromUtc = null, DateTime? toUtc = null)
    {
        var query = _context.WarehouseStockDocuments
            .AsNoTracking()
            .Where(x => companyId == null || x.CompanyId == companyId);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(x =>
                x.DocumentNo.ToLower().Contains(s) ||
                x.Warehouse.Name.ToLower().Contains(s) ||
                x.Id.ToString().Contains(s));
        }

        if (warehouseId is { } warehouse)
            query = query.Where(x => x.WarehouseId == warehouse);
        if (fromUtc is { } from)
            query = query.Where(x => x.CreatedAtUtc >= from);
        if (toUtc is { } to)
            query = query.Where(x => x.CreatedAtUtc <= to);

        return query;
    }

    public async Task<List<WarehouseStockDocument>> SearchByCompanyAsync(
        int companyId,
        string? search,
        CancellationToken cancellationToken)
        => await Filtered(companyId, search)
            .Include(x => x.Warehouse)
            .Include(x => x.Lines)
            .OrderByDescending(x => x.Id)
            .ToListAsync(cancellationToken);

    public async Task<(List<WarehouseStockDocument> Items, Dictionary<int, int> LineCounts, int Total)> SearchPageAsync(
        int? companyId, string? search, int? warehouseId, DateTime? fromUtc, DateTime? toUtc, int skip, int take,
        CancellationToken cancellationToken)
    {
        var filtered = Filtered(companyId, search, warehouseId, fromUtc, toUtc);
        var total = await filtered.CountAsync(cancellationToken);

        var items = await filtered
            .Include(x => x.Warehouse)
            .OrderByDescending(x => x.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

        var ids = items.Select(x => x.Id).ToList();
        var lineCounts = await _context.WarehouseStockLines
            .AsNoTracking()
            .Where(l => ids.Contains(l.WarehouseStockDocumentId))
            .GroupBy(l => l.WarehouseStockDocumentId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);

        return (items, lineCounts, total);
    }

    public async Task<List<WarehouseStockDocument>> GetByWarehouseIdAsync(
        int warehouseId,
        CancellationToken cancellationToken)
    {
        return await _context.WarehouseStockDocuments
            .AsNoTracking()
            .Include(x => x.Warehouse)
            .Include(x => x.Lines)
            .ThenInclude(l => l.StockItem)
            .Where(x => x.WarehouseId == warehouseId)
            .OrderByDescending(x => x.Id)
            .ToListAsync(cancellationToken);
    }

    public void Update(WarehouseStockDocument document)
    {
        _context.WarehouseStockDocuments.Update(document);
    }

    public void Remove(WarehouseStockDocument document)
    {
        _context.WarehouseStockDocuments.Remove(document);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<WarehouseDocumentCards> GetCardsAsync(int companyId, CancellationToken ct)
    {
        var documents = _context.WarehouseStockDocuments.AsNoTracking().Where(d => d.CompanyId == companyId);
        var statuses = await documents.GroupBy(d => d.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var lines = await documents
            .Where(d => d.Status == WarehouseStockDocumentStatus.Approved)
            .SelectMany(d => d.Lines)
            .Select(l => new { l.StockItemId, l.Quantity })
            .ToListAsync(ct);

        int Of(WarehouseStockDocumentStatus status) => statuses.Where(s => s.Key == status).Sum(s => s.Count);
        return new WarehouseDocumentCards(
            statuses.Sum(s => s.Count),
            Of(WarehouseStockDocumentStatus.Approved),
            Of(WarehouseStockDocumentStatus.Draft),
            lines.Sum(l => l.Quantity),
            lines.Select(l => l.StockItemId).Distinct().Count());
    }
}
