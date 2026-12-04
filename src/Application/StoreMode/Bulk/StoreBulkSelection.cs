using Application.Common.Exceptions;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Bulk.Dtos.Request;
using Application.StoreMode.Bulk.Models;

namespace Application.StoreMode.Bulk;

internal static class StoreBulkSelection
{
    private const int MaxItems = 500;

    /// <summary>The chosen objects as they are now, only those of the company.</summary>
    public static async Task<List<StoreBulkRecord>> LoadAsync(
        IStoreBulkRepository repository, int companyId, List<StoreBulkKey> items, int userId, CancellationToken ct)
    {
        if (items is null || items.Count == 0)
            throw new BadRequestException("Heç bir obyekt seçilməyib.");
        if (items.Count > MaxItems)
            throw new BadRequestException($"Bir dəfəyə ən çox {MaxItems} obyekt seçilə bilər.");

        var found = new List<StoreBulkRecord>();
        foreach (var group in items.GroupBy(i => i.Type).Where(g => Enum.IsDefined(g.Key)))
        {
            found.AddRange(await repository.GetAsync(
                companyId, group.Key, group.Select(i => i.Id).Distinct().ToList(), userId, ct));
        }

        return found;
    }
}
