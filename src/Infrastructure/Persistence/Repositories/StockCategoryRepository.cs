using Application.StockCategory.Dtos.Response;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.WarehouseAndStock;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

public class StockCategoryRepository : IStockCategoryRepository
{
    private readonly AppDbContext _context;

    public StockCategoryRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<StockCategory?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        return await _context.Categories
            .Include(x => x.Company)
            .Include(x => x.Parent)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<StockCategory?> GetByIdWithChildrenAsync(int id, CancellationToken cancellationToken)
    {
        return await _context.Categories
            .Include(x => x.Company)
            .Include(x => x.Parent)
            .Include(x => x.Children.Where(c => !c.IsDeleted))
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<List<StockCategory>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await _context.Categories
            .Include(x => x.Company)
            .Include(x => x.Parent)
            .Include(x => x.Children.Where(c => !c.IsDeleted))
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<List<StockCategory>> GetAllByCompanyIdAsync(int companyId, CancellationToken cancellationToken)
    {
        return await _context.Categories
            .Where(x => !x.IsDeleted && x.CompanyId == companyId)
            .Include(x => x.Parent)
            .Include(x => x.Children.Where(c => !c.IsDeleted))
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<List<StockCategory>> GetActiveByCompanyIdAsync(int companyId, CancellationToken cancellationToken)
    {
        return await _context.Categories
            .Where(x => !x.IsDeleted && x.CompanyId == companyId && x.IsActive)
            .Include(x => x.Parent)
            .Include(x => x.Children.Where(c => !c.IsDeleted))
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<List<StockCategory>> GetRootCategoriesByCompanyIdAsync(int companyId, CancellationToken cancellationToken)
    {
        return await _context.Categories
            .Where(x => !x.IsDeleted && x.CompanyId == companyId && x.ParentId == null)
            .Include(x => x.Children.Where(c => !c.IsDeleted))
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<List<StockCategory>> GetChildrenByParentIdAsync(int parentId, CancellationToken cancellationToken)
    {
        return await _context.Categories
            .Where(x => !x.IsDeleted && x.ParentId == parentId)
            .Include(x => x.Parent)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsAsync(int id, CancellationToken cancellationToken)
    {
        return await _context.Categories
            .AnyAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<bool> ExistsInCompanyAsync(int id, int companyId, CancellationToken cancellationToken)
    {
        return await _context.Categories
            .AnyAsync(x => x.Id == id && x.CompanyId == companyId, cancellationToken);
    }

    public async Task<bool> ExistsByNameAsync(string name, int companyId, CancellationToken cancellationToken)
    {
        return await _context.Categories
            .AnyAsync(x => !x.IsDeleted && x.CompanyId == companyId && x.Name.ToLower() == name.ToLower(), cancellationToken);
    }

    public async Task<bool> ExistsByNameAsync(string name, int companyId, int excludeId, CancellationToken cancellationToken)
    {
        return await _context.Categories
            .AnyAsync(x =>
                !x.IsDeleted && x.CompanyId == companyId &&
                x.Id != excludeId &&
                x.Name.ToLower() == name.ToLower(),
                cancellationToken);
    }

    public async Task<bool> BelongsToCompanyAsync(int categoryId, int companyId, CancellationToken cancellationToken)
    {
        return await _context.Categories
            .AnyAsync(x => x.Id == categoryId && x.CompanyId == companyId, cancellationToken);
    }

    public async Task<bool> HasChildrenAsync(int id, CancellationToken cancellationToken)
    {
        return await _context.Categories
            .AnyAsync(x => x.ParentId == id && !x.IsDeleted, cancellationToken);
    }

    public async Task AddAsync(StockCategory stockCategory, CancellationToken cancellationToken)
    {
        await _context.Categories.AddAsync(stockCategory, cancellationToken);
    }

    public void Update(StockCategory stockCategory)
    {
        _context.Categories.Update(stockCategory);
    }

    public void Delete(StockCategory stockCategory)
    {
        _context.Categories.Remove(stockCategory);
    }
    public async Task<List<StockCategory>> GetByCompanyIdAsync(int companyId, CancellationToken cancellationToken)
    {
        return await _context.Categories
            .Where(x => !x.IsDeleted && x.CompanyId == companyId)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<StockCategoryCards> GetCardsAsync(int companyId, CancellationToken ct)
    {
        var categories = _context.Categories.AsNoTracking().Where(c => c.CompanyId == companyId && !c.IsDeleted);
        return new StockCategoryCards(
            await categories.CountAsync(ct),
            await categories.CountAsync(c => c.IsActive, ct),
            await _context.StockItems.CountAsync(i => i.CompanyId == companyId && !i.IsDeleted, ct));
    }

    public async Task<Dictionary<int, int>> GetItemCountsAsync(IReadOnlyCollection<int> categoryIds, CancellationToken ct)
        => await _context.StockItems.AsNoTracking()
            .Where(i => !i.IsDeleted && categoryIds.Contains(i.CategoryId))
            .GroupBy(i => i.CategoryId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);
}