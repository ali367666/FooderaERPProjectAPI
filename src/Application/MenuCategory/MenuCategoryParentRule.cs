using Application.Common.Exceptions;
using Application.Common.Interfaces.Abstracts.Repositories;

namespace Application.MenuCategories;

internal static class MenuCategoryParentRule
{
    /// <summary>
    /// The parent must be a category of the same company and must not sit below the category itself.
    /// </summary>
    public static async Task EnsureValidAsync(
        IMenuCategoryRepository repository,
        int companyId,
        int? categoryId,
        int? parentId,
        CancellationToken cancellationToken)
    {
        if (parentId is null)
            return;

        if (parentId == categoryId)
            throw new BadRequestException("Kateqoriya öz-özünün alt-kateqoriyası ola bilməz.");

        var parents = await repository.GetParentMapAsync(companyId, cancellationToken);
        if (!parents.ContainsKey(parentId.Value))
            throw new BadRequestException("Üst kateqoriya tapılmadı.");

        var visited = new HashSet<int>();
        for (var current = parentId; current is { } id && visited.Add(id); current = parents.GetValueOrDefault(id))
        {
            if (id == categoryId)
                throw new BadRequestException("Kateqoriyanın öz alt kateqoriyası ona üst kateqoriya ola bilməz.");
        }
    }
}
