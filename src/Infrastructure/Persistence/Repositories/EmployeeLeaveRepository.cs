using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

public class EmployeeLeaveRepository : IEmployeeLeaveRepository
{
    private readonly AppDbContext _context;

    public EmployeeLeaveRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<List<EmployeeLeave>> GetAllAsync(int companyId, int? employeeId, CancellationToken cancellationToken)
        => _context.EmployeeLeaves.AsNoTracking()
            .Include(l => l.Employee)
            .Where(l => l.CompanyId == companyId && (employeeId == null || l.EmployeeId == employeeId))
            .OrderByDescending(l => l.FromDate)
            .ToListAsync(cancellationToken);

    public Task<EmployeeLeave?> GetByIdAsync(int id, int companyId, CancellationToken cancellationToken)
        => _context.EmployeeLeaves.FirstOrDefaultAsync(l => l.Id == id && l.CompanyId == companyId, cancellationToken);

    public Task<bool> OverlapsAsync(int employeeId, DateTime from, DateTime to, CancellationToken cancellationToken)
        => _context.EmployeeLeaves.AnyAsync(
            l => l.EmployeeId == employeeId && l.FromDate <= to && l.ToDate >= from, cancellationToken);

    public async Task AddAsync(EmployeeLeave leave, CancellationToken cancellationToken)
        => await _context.EmployeeLeaves.AddAsync(leave, cancellationToken);

    public void Remove(EmployeeLeave leave) => _context.EmployeeLeaves.Remove(leave);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => _context.SaveChangesAsync(cancellationToken);
}
