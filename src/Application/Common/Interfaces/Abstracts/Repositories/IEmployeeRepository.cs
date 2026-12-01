using Application.Employees.Dtos.Response;
using Domain.Entities;

namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface IEmployeeRepository
{
    Task AddAsync(Employee employee, CancellationToken cancellationToken);
    Task<Employee?> GetByIdAsync(int id, CancellationToken cancellationToken);
    Task<Employee?> GetByIdAsync(int id, int companyId, CancellationToken cancellationToken);
    Task<List<Employee>> GetAllAsync(int companyId, CancellationToken cancellationToken);
    Task<List<Employee>> GetByPositionAsync(
        int companyId,
        int? positionId,
        string? positionName,
        CancellationToken cancellationToken);
    Task<bool> ExistsByUserIdAsync(int userId, CancellationToken cancellationToken);
    Task<bool> ExistsByEmailOrPhoneAsync(
        int companyId,
        string? email,
        string? phoneNumber,
        int? excludeEmployeeId,
        CancellationToken cancellationToken);
    Task<Employee?> GetByUserIdAsync(int userId, int companyId, CancellationToken cancellationToken);
    void Update(Employee employee);
    void Delete(Employee employee);
    Task SaveChangesAsync(CancellationToken cancellationToken);

    Task<EmployeeCards> GetCardsAsync(int companyId, DateTime today, CancellationToken ct);

    Task<Dictionary<int, string?>> GetPhotosAsync(IReadOnlyCollection<int> employeeIds, CancellationToken ct);

    Task<HashSet<int>> GetIdsOnLeaveAsync(IReadOnlyCollection<int> employeeIds, DateTime today, CancellationToken ct);
}