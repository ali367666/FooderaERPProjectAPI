using Domain.Entities;

namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface IEmployeeLeaveRepository
{
    /// <summary>Newest first, with the employee.</summary>
    Task<List<EmployeeLeave>> GetAllAsync(int companyId, int? employeeId, CancellationToken cancellationToken);
    Task<EmployeeLeave?> GetByIdAsync(int id, int companyId, CancellationToken cancellationToken);
    Task<bool> OverlapsAsync(int employeeId, DateTime from, DateTime to, CancellationToken cancellationToken);
    Task AddAsync(EmployeeLeave leave, CancellationToken cancellationToken);
    void Remove(EmployeeLeave leave);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
