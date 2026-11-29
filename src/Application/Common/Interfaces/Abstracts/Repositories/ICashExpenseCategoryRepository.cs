using Domain.Entities;

namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface ICashExpenseCategoryRepository
{
    Task<List<CashExpenseCategory>> GetAllAsync(int companyId, CancellationToken cancellationToken);
    Task<CashExpenseCategory?> GetByIdAsync(int id, int companyId, CancellationToken cancellationToken);
    Task<bool> NameExistsAsync(int companyId, string name, CancellationToken cancellationToken);
    Task AddAsync(CashExpenseCategory category, CancellationToken cancellationToken);
    void Remove(CashExpenseCategory category);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
