using Application.StoreMode.Bulk.Dtos.Request;
using Application.StoreMode.Bulk.Models;
using Domain.Enums;

namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface IStoreBulkRepository
{
    /// <summary>Objects of one type with their mark and whether they may be deleted.</summary>
    Task<List<StoreBulkRecord>> SearchAsync(
        int companyId, StoreBulkObjectType type, DateTime? fromUtc, DateTime? toUtc, string? search,
        int currentUserId, CancellationToken ct);

    /// <summary>The same for chosen ids; ids of another company are simply not found.</summary>
    Task<List<StoreBulkRecord>> GetAsync(
        int companyId, StoreBulkObjectType type, IReadOnlyCollection<int> ids, int currentUserId, CancellationToken ct);

    Task SetMarksAsync(
        int companyId, IReadOnlyCollection<StoreBulkKey> items, bool mark, int userId, CancellationToken ct);

    /// <summary>Removes an object that may be deleted (not users: they go through the identity service).</summary>
    Task DeleteAsync(int companyId, StoreBulkObjectType type, int id, CancellationToken ct);
}
