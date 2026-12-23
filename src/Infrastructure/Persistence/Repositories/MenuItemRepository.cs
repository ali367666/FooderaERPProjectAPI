using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Repositories;

public class MenuItemRepository : IMenuItemRepository
{
    private readonly AppDbContext _context;

    public MenuItemRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(MenuItem menuItem, CancellationToken cancellationToken)
    {
        await _context.MenuItems.AddAsync(menuItem, cancellationToken);
    }

    public async Task<MenuItem?> GetByIdAsync(int id, int companyId, CancellationToken cancellationToken)
    {
        return await _context.MenuItems
            .Include(x => x.MenuCategory)
            .Include(x => x.ItemType)
            .Include(x => x.StockItem)
            .Include(x => x.Printer)
            .Include(x => x.SetPrinter)
            .Include(x => x.Branches)
            .Include(x => x.Variants)
            .Include(x => x.SetComponents)
                .ThenInclude(x => x.ComponentMenuItem)
                    .ThenInclude(m => m.Branches)
            .FirstOrDefaultAsync(x => x.Id == id && x.CompanyId == companyId, cancellationToken);
    }

    public async Task<List<MenuItem>> GetByIdsAsync(IReadOnlyCollection<int> ids, int companyId, CancellationToken cancellationToken)
    {
        return await _context.MenuItems
            .Include(x => x.StockItem)
            .Include(x => x.Branches)
            .Include(x => x.Variants)
            .Include(x => x.SetComponents)
                .ThenInclude(x => x.ComponentMenuItem)
                    .ThenInclude(m => m.Branches)
            .Where(x => x.CompanyId == companyId && !x.IsDeleted && ids.Contains(x.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<MenuItem>> GetAllAsync(int companyId, CancellationToken cancellationToken)
    {
        return await _context.MenuItems
            .Include(x => x.MenuCategory)
                .ThenInclude(c => c.ParentCategory)
            .Include(x => x.ItemType)
            .Include(x => x.StockItem)
            .Include(x => x.Printer)
            .Include(x => x.SetPrinter)
            .Include(x => x.Branches)
            .Include(x => x.Variants)
            .Where(x => x.CompanyId == companyId && !x.IsDeleted)
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> AreCompanyBranchesAsync(int companyId, IReadOnlyCollection<int> restaurantIds, CancellationToken cancellationToken)
        => await _context.Restaurants.CountAsync(r => r.CompanyId == companyId && restaurantIds.Contains(r.Id), cancellationToken) == restaurantIds.Count;

    public async Task<bool> ExistsByNameAsync(int companyId, int categoryId, string name, CancellationToken cancellationToken)
    {
        name = name.Trim().ToLower();

        return await _context.MenuItems
            .AnyAsync(x =>
                x.CompanyId == companyId && !x.IsDeleted &&
                x.MenuCategoryId == categoryId &&
                x.Name.ToLower() == name,
                cancellationToken);
    }

    public async Task<bool> ExistsByItemTypeIdAsync(int itemTypeId, CancellationToken cancellationToken)
    {
        return await _context.MenuItems.AnyAsync(x => x.ItemTypeId == itemTypeId && !x.IsDeleted, cancellationToken);
    }

    public void Update(MenuItem menuItem)
    {
        _context.MenuItems.Update(menuItem);
    }

    public void Delete(MenuItem menuItem)
    {
        _context.MenuItems.Remove(menuItem);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }
    
}