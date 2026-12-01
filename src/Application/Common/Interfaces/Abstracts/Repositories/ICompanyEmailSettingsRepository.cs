using Domain.Entities;

namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface ICompanyEmailSettingsRepository
{
    Task<CompanyEmailSettings?> GetByCompanyIdAsync(int companyId, CancellationToken cancellationToken);
    Task<bool> ExistsAsync(int companyId, CancellationToken cancellationToken);
    Task AddAsync(CompanyEmailSettings settings, CancellationToken cancellationToken);
    void Remove(CompanyEmailSettings settings);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
