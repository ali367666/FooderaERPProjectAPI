using Application.PublicMenu.Dtos;

namespace Application.PublicMenu.Services;

public interface IPublicMenuBuilder
{
    /// <summary>The current categories and products as a customer of the branch sees them, all marked available.</summary>
    Task<List<PublicMenuCategoryResponse>> BuildCategoriesAsync(int companyId, CancellationToken cancellationToken, int? restaurantId = null);

    /// <summary>Ids of the products the branch can't make right now (a recipe ingredient is out of stock).</summary>
    Task<HashSet<int>> GetOutOfStockMenuItemIdsAsync(int companyId, int restaurantId, CancellationToken cancellationToken);

    /// <summary>Fingerprint of the menu's content (names, prices, pictures...), independent of stock.</summary>
    string ComputeHash(IReadOnlyCollection<PublicMenuCategoryResponse> categories);
}
