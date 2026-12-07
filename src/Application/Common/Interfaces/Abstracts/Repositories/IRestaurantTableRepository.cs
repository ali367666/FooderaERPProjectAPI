using Application.RestaurantTables.Dtos.Response;
using Domain.Entities;

namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface IRestaurantTableRepository
{
    Task AddAsync(Domain.Entities.RestaurantTable table, CancellationToken cancellationToken);
    Task<Domain.Entities.RestaurantTable?> GetByIdAsync(int id, int companyId, CancellationToken cancellationToken);
    Task<List<Domain.Entities.RestaurantTable>> GetAllAsync(int companyId, CancellationToken cancellationToken);
    Task<List<Domain.Entities.RestaurantTable>> GetAllByRestaurantAsync(int companyId, int restaurantId, CancellationToken cancellationToken);
    /// <summary>The company's tables (optionally one restaurant's) with their section, for the POS tables search.</summary>
    Task<List<Domain.Entities.RestaurantTable>> GetForSearchAsync(int companyId, int? restaurantId, CancellationToken cancellationToken);

    /// <summary>A branch's virtual table of the given type and name (e.g. the shared "Tez satış" table), or null.</summary>
    Task<Domain.Entities.RestaurantTable?> GetVirtualAsync(
        int companyId, int restaurantId, Domain.Enums.RestaurantTableType type, string name, CancellationToken cancellationToken);

    /// <summary>The company a branch belongs to, or null when there is no such branch. Lets the SuperAdmin act on a branch without a company picked.</summary>
    Task<int?> GetRestaurantCompanyIdAsync(int restaurantId, CancellationToken cancellationToken);

    Task<bool> RestaurantExistsAsync(int companyId, int restaurantId, CancellationToken cancellationToken);

    /// <summary>
    /// Whether the branch already has a table of this name in the same hall (section). The same name may repeat in different halls -
    /// "Masa 1" in the main hall and "Masa 1" in a banquet hall are two tables. Tables without a hall share one namespace per branch.
    /// </summary>
    Task<bool> ExistsByNameAsync(int companyId, int restaurantId, int? sectionId, string name, CancellationToken cancellationToken);
    Task<bool> ExistsByNameAsync(int companyId, int restaurantId, int? sectionId, int excludeId, string name, CancellationToken cancellationToken);

    void Update(Domain.Entities.RestaurantTable table);
    void Delete(Domain.Entities.RestaurantTable table);
    Task SaveChangesAsync(CancellationToken cancellationToken);

    Task<TableCards> GetCardsAsync(int companyId, int? restaurantId, Domain.Enums.RestaurantTableType? type, CancellationToken ct);
}