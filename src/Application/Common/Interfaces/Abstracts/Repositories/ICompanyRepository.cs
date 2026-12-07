using Domain.Entities;
using System.Linq.Expressions;

public interface ICompanyRepository
{
    Task<List<Company>> GetAllAsync(bool includeArchived, CancellationToken cancellationToken);
    Task<Company?> GetByIdAsync(int id, CancellationToken cancellationToken);
    Task<Company?> GetByCompanyCodeAsync(string companyCode, CancellationToken cancellationToken);
    Task<bool> AnyAsync(Expression<Func<Company, bool>> predicate, CancellationToken cancellationToken);
    Task AddAsync(Company company, CancellationToken cancellationToken);
    void Update(Company company);
    void Delete(Company company);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
    Task<bool> ExistsAsync(int id, CancellationToken cancellationToken);

    /// <summary>The company exists and is a customer (not the platform's own company).</summary>
    Task<bool> TenantExistsAsync(int id, CancellationToken cancellationToken);
    Task<Dictionary<int, Application.Company.Dtos.Responce.CompanyStatsRow>> GetStatsAsync(IReadOnlyCollection<int> companyIds, CancellationToken cancellationToken);
}