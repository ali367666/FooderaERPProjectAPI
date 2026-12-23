using Application.Counterparty.Dtos.Response;
using Domain.Constants;
using Application.Common.Helpers;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

public class CounterpartyRepository : ICounterpartyRepository
{
    private readonly AppDbContext _context;

    public CounterpartyRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(Counterparty counterparty, CancellationToken cancellationToken)
    {
        await _context.Counterparties.AddAsync(counterparty, cancellationToken);
    }

    public async Task<Counterparty?> GetByIdAsync(int id, int companyId, CancellationToken cancellationToken)
    {
        return await _context.Counterparties
            .Include(x => x.Category)
            .FirstOrDefaultAsync(x => x.Id == id && x.CompanyId == companyId, cancellationToken);
    }

    public async Task<List<Counterparty>> GetAllByCompanyAsync(int companyId, CancellationToken cancellationToken)
    {
        return await _context.Counterparties
            .Include(x => x.Category)
            .Where(x => x.CompanyId == companyId && !x.IsDeleted)
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsByNameAsync(int companyId, string name, int? excludeId, CancellationToken cancellationToken)
    {
        return await _context.Counterparties
            .AnyAsync(x => x.CompanyId == companyId && !x.IsDeleted && x.Name.ToLower() == name.ToLower() && (excludeId == null || x.Id != excludeId), cancellationToken);
    }

    public async Task<bool> ExistsByCategoryIdAsync(int categoryId, CancellationToken cancellationToken)
    {
        return await _context.Counterparties.AnyAsync(x => x.CategoryId == categoryId && !x.IsDeleted, cancellationToken);
    }

    public async Task AddDebtEntryAsync(CounterpartyDebtEntry entry, CancellationToken cancellationToken)
    {
        await _context.CounterpartyDebtEntries.AddAsync(entry, cancellationToken);
    }

    public async Task<List<CounterpartyDebtEntry>> GetDebtEntriesAsync(int counterpartyId, int companyId, CancellationToken cancellationToken)
    {
        return await _context.CounterpartyDebtEntries
            .AsNoTracking()
            .Include(x => x.Order)
            .Where(x => x.CounterpartyId == counterpartyId && x.CompanyId == companyId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .ToListAsync(cancellationToken);
    }

    public void Update(Counterparty counterparty) => _context.Counterparties.Update(counterparty);
    public void Delete(Counterparty counterparty) => _context.Counterparties.Remove(counterparty);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => _context.SaveChangesAsync(cancellationToken);

    public async Task<CounterpartyCards> GetCardsAsync(int companyId, CancellationToken ct)
    {
        var rows = await _context.Counterparties.AsNoTracking()
            .Where(c => c.CompanyId == companyId && !c.IsDeleted)
            .Select(c => new { c.IsActive, c.IsBank, c.CurrentDebtAmount, Category = c.Category.Name })
            .ToListAsync(ct);

        return new CounterpartyCards(
            rows.Count,
            rows.Count(c => c.IsActive),
            rows.Count(c => IsSupplier(c.Category)),
            rows.Count(c => c.IsBank),
            rows.Sum(c => c.CurrentDebtAmount));
    }

    // Older companies have supplier categories typed without the Azerbaijani letters, so names are compared folded.
    private static bool IsSupplier(string category)
        => SearchText.Fold(category) == SearchText.Fold(CounterpartyCategoryNames.Supplier)
            || SearchText.Fold(category) == SearchText.Fold(CounterpartyCategoryNames.MainSupplier);
}
