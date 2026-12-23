using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

public class CashExpenseCategoryRepository : ICashExpenseCategoryRepository
{
    private readonly AppDbContext _context;

    public CashExpenseCategoryRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<List<CashExpenseCategory>> GetAllAsync(int companyId, CancellationToken cancellationToken)
        => _context.CashExpenseCategories.AsNoTracking()
            .Where(c => c.CompanyId == companyId && !c.IsDeleted)
            .OrderBy(c => c.Name)
            .ToListAsync(cancellationToken);

    public Task<CashExpenseCategory?> GetByIdAsync(int id, int companyId, CancellationToken cancellationToken)
        => _context.CashExpenseCategories.FirstOrDefaultAsync(c => c.Id == id && c.CompanyId == companyId, cancellationToken);

    public Task<bool> NameExistsAsync(int companyId, string name, CancellationToken cancellationToken)
        => _context.CashExpenseCategories.AnyAsync(c => c.CompanyId == companyId && !c.IsDeleted && c.Name.ToLower() == name.ToLower(), cancellationToken);

    public async Task AddAsync(CashExpenseCategory category, CancellationToken cancellationToken)
        => await _context.CashExpenseCategories.AddAsync(category, cancellationToken);

    public void Remove(CashExpenseCategory category) => _context.CashExpenseCategories.Remove(category);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => _context.SaveChangesAsync(cancellationToken);
}
