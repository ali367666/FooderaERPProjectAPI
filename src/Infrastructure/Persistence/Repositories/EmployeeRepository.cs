using Application.Employees.Dtos.Response;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Repositories;

public class EmployeeRepository : IEmployeeRepository
{
    private readonly AppDbContext _context;

    public EmployeeRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(Employee employee, CancellationToken cancellationToken)
    {
        await _context.Employees.AddAsync(employee, cancellationToken);
    }

    public async Task<Employee?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        return await _context.Employees
            .Include(x => x.Department)
            .Include(x => x.Position)
            .Include(x => x.Restaurant)
            .Include(x => x.User)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<Employee?> GetByIdAsync(int id, int companyId, CancellationToken cancellationToken)
    {
        return await _context.Employees
            .Include(x => x.Department)
            .Include(x => x.Position)
            .Include(x => x.Restaurant)
            .Include(x => x.User)
            .FirstOrDefaultAsync(x => x.Id == id && x.CompanyId == companyId, cancellationToken);
    }

    public async Task<List<Employee>> GetAllAsync(int companyId, CancellationToken cancellationToken)
    {
        return await _context.Employees
            .Include(x => x.Department)
            .Include(x => x.Position)
            .Include(x => x.Restaurant)
            .Include(x => x.User)
            .Where(x => x.CompanyId == companyId)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Employee>> GetByPositionAsync(
        int companyId,
        int? positionId,
        string? positionName,
        CancellationToken cancellationToken)
    {
        var query = _context.Employees
            .Include(x => x.Department)
            .Include(x => x.Position)
            .Include(x => x.Restaurant)
            .Include(x => x.User)
            .Where(x => x.CompanyId == companyId);

        if (positionId.HasValue && positionId.Value > 0)
        {
            query = query.Where(x => x.PositionId == positionId.Value);
        }
        else if (!string.IsNullOrWhiteSpace(positionName))
        {
            var normalizedPositionName = positionName.Trim().ToLower();
            query = query.Where(x =>
                x.Position != null &&
                x.Position.Name != null &&
                x.Position.Name.Trim().ToLower() == normalizedPositionName);
        }

        return await query.ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsByUserIdAsync(int userId, CancellationToken cancellationToken)
    {
        return await _context.Employees
            .AnyAsync(x => x.UserId == userId, cancellationToken);
    }

    public async Task<bool> ExistsByEmailOrPhoneAsync(
        int companyId,
        string? email,
        string? phoneNumber,
        int? excludeEmployeeId,
        CancellationToken cancellationToken)
    {
        var trimmedEmail = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        var trimmedPhone = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();

        if (trimmedEmail is null && trimmedPhone is null)
            return false;

        var query = _context.Employees.Where(x => x.CompanyId == companyId);

        if (excludeEmployeeId.HasValue)
            query = query.Where(x => x.Id != excludeEmployeeId.Value);

        return await query.AnyAsync(x =>
            (trimmedEmail != null && x.Email == trimmedEmail) ||
            (trimmedPhone != null && x.PhoneNumber == trimmedPhone),
            cancellationToken);
    }

    public async Task<Employee?> GetByUserIdAsync(int userId, int companyId, CancellationToken cancellationToken)
    {
        return await _context.Employees
            .FirstOrDefaultAsync(x => x.UserId == userId && x.CompanyId == companyId, cancellationToken);
    }

    public void Update(Employee employee)
    {
        _context.Employees.Update(employee);
    }

    public void Delete(Employee employee)
    {
        _context.Employees.Remove(employee);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<EmployeeCards> GetCardsAsync(int companyId, DateTime today, CancellationToken ct)
    {
        var employees = _context.Employees.AsNoTracking().Where(e => e.CompanyId == companyId);
        var onLeave = await _context.EmployeeLeaves
            .Where(l => l.CompanyId == companyId && l.FromDate <= today && l.ToDate >= today && l.Employee.IsActive)
            .Select(l => l.EmployeeId)
            .Distinct()
            .CountAsync(ct);
        return new EmployeeCards(await employees.CountAsync(ct), await employees.CountAsync(e => e.IsActive, ct), null, onLeave);
    }

    public async Task<Dictionary<int, string?>> GetPhotosAsync(IReadOnlyCollection<int> employeeIds, CancellationToken ct)
        => await _context.Employees.AsNoTracking()
            .Where(e => employeeIds.Contains(e.Id) && e.User != null)
            .Select(e => new { e.Id, e.User!.AvatarUrl })
            .ToDictionaryAsync(x => x.Id, x => x.AvatarUrl, ct);

    public async Task<HashSet<int>> GetIdsOnLeaveAsync(IReadOnlyCollection<int> employeeIds, DateTime today, CancellationToken ct)
        => (await _context.EmployeeLeaves.AsNoTracking()
                .Where(l => employeeIds.Contains(l.EmployeeId) && l.FromDate <= today && l.ToDate >= today)
                .Select(l => l.EmployeeId)
                .ToListAsync(ct))
            .ToHashSet();
}