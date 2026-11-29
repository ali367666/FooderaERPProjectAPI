using Application.CashMovement.Models;
namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface ICashMovementRepository
{
    Task AddAsync(Domain.Entities.CashMovement movement, CancellationToken cancellationToken);
    Task<List<Domain.Entities.CashMovement>> GetAllByRestaurantAsync(
        int companyId, int restaurantId, DateTime from, DateTime to, CancellationToken cancellationToken);
    /// <summary>Paid orders (split by payment method) and cash movements of the branch since the given moment.</summary>
    Task<TillTotals> GetTillTotalsAsync(int companyId, int restaurantId, DateTime fromUtc, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
