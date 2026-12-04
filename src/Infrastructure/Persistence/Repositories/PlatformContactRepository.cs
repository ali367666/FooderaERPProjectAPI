using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Repositories;

public class PlatformContactRepository : IPlatformContactRepository
{
    private readonly AppDbContext _db;

    public PlatformContactRepository(AppDbContext db)
    {
        _db = db;
    }

    public Task<PlatformContact?> GetAsync(CancellationToken ct) =>
        _db.PlatformContacts.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);

    public async Task AddAsync(PlatformContact contact, CancellationToken ct) => await _db.PlatformContacts.AddAsync(contact, ct);

    public Task SaveChangesAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}
