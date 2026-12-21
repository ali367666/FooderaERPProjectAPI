using Domain.Entities;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(int id, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(int id, CancellationToken cancellationToken);

    Task<User?> GetByCompanyAndCodeAsync(int companyId, string code, CancellationToken cancellationToken);

    /// <summary>The SuperAdmin account(s) of the company that has this company code.</summary>
    Task<List<User>> GetCompanySuperAdminsByCompanyCodeAsync(string companyCode, CancellationToken cancellationToken);

    Task<User?> GetByRfidCardIdAsync(int companyId, string rfidCardId, CancellationToken cancellationToken);

    Task<bool> HasRotatingPinRoleAsync(int userId, CancellationToken cancellationToken);
    Task<bool> HasPermissionAsync(int userId, string permission, CancellationToken cancellationToken);

    Task<List<User>> GetAllByWarehouseIdAsync(int warehouseId, CancellationToken cancellationToken);

    void Update(User user);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}