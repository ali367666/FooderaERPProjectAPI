using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

public class CompanyEmailSettingsRepository : ICompanyEmailSettingsRepository
{
    private readonly AppDbContext _context;

    public CompanyEmailSettingsRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<CompanyEmailSettings?> GetByCompanyIdAsync(int companyId, CancellationToken cancellationToken)
        => _context.CompanyEmailSettings.FirstOrDefaultAsync(x => x.CompanyId == companyId, cancellationToken);

    public Task<bool> ExistsAsync(int companyId, CancellationToken cancellationToken)
        => _context.CompanyEmailSettings.AnyAsync(x => x.CompanyId == companyId, cancellationToken);

    public async Task AddAsync(CompanyEmailSettings settings, CancellationToken cancellationToken)
        => await _context.CompanyEmailSettings.AddAsync(settings, cancellationToken);

    public void Remove(CompanyEmailSettings settings) => _context.CompanyEmailSettings.Remove(settings);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => _context.SaveChangesAsync(cancellationToken);
}
