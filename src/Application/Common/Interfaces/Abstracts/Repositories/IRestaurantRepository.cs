using Application.Restaurant.Dtos.Response;
using System.Linq.Expressions;
using Domain.Entities;

namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface IRestaurantRepository
{
    Task AddAsync(Domain.Entities.Restaurant restaurant, CancellationToken cancellationToken);
    void Update(Domain.Entities.Restaurant restaurant);
    void Delete(Domain.Entities.Restaurant restaurant);

    /// <summary>True when the branch carries business data (orders, staff, reservations, tables, warehouses, shifts, cash, finance, sales, users).</summary>
    Task<bool> IsInUseAsync(int restaurantId, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);

    Task<Domain.Entities.Restaurant?> GetByIdAsync(int id, CancellationToken cancellationToken);
    Task<List<Domain.Entities.Restaurant>> GetAllAsync(CancellationToken cancellationToken);
    Task<List<Domain.Entities.Restaurant>> GetByCompanyIdAsync(int companyId, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(int id, CancellationToken cancellationToken);

    /// <summary>Makes the seat the company's only head office.</summary>
    Task SetHeadOfficeAsync(int companyId, int restaurantId, CancellationToken cancellationToken);
    Task<bool> ExistsAsync(Expression<Func<Domain.Entities.Restaurant, bool>> predicate, CancellationToken cancellationToken);

    Task<BranchCards> GetCardsAsync(int companyId, CancellationToken ct);

    /// <summary>Modules switched on and QR menu views of each branch.</summary>
    Task<Dictionary<int, (int Modules, int Views)>> GetBranchFiguresAsync(IReadOnlyCollection<int> restaurantIds, CancellationToken ct);
}