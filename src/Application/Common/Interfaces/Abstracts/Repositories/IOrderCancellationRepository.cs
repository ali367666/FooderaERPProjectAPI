using Domain.Entities;

namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface IOrderCancellationRepository
{
    /// <summary>
    /// Stages a cancellation record (it is saved by the caller's SaveChanges, together with the
    /// order change itself). Fills CancelledByName from the user's account.
    /// </summary>
    Task AddAsync(OrderCancellation cancellation, CancellationToken cancellationToken);

    /// <summary>The order's products cancelled after reaching the kitchen whose slip has not been printed yet (tracked, so they can be marked).</summary>
    Task<List<OrderCancellation>> GetUnprintedAfterKitchenAsync(int orderId, int companyId, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
