using Domain.Entities;

namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface IPlatformContactRepository
{
    Task<PlatformContact?> GetAsync(CancellationToken ct);
    Task AddAsync(PlatformContact contact, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
}
