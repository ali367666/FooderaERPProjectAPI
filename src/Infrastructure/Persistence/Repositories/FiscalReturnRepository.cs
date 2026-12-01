using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Domain.Entities.StoreMode;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Repositories;

public class FiscalReturnRepository : IFiscalReturnRepository
{
    private readonly AppDbContext _context;

    public FiscalReturnRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<StoreSaleReturn?> GetStoreReturnAsync(int id, CancellationToken ct) =>
        _context.Set<StoreSaleReturn>()
            .Include(x => x.StoreSale)
            .Include(x => x.Lines).ThenInclude(l => l.StoreSaleLine)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<SaleReturn?> GetSaleReturnAsync(int id, CancellationToken ct) =>
        _context.Set<SaleReturn>()
            .Include(x => x.Order)
            .Include(x => x.Lines).ThenInclude(l => l.MenuItem)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task SaveChangesAsync(CancellationToken ct) => _context.SaveChangesAsync(ct);
}
