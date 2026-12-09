using Application.StockMovements.Dtos.Response;
using Domain.Entities.WarehouseAndStock;

namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface IStockMovementRepository
{
    Task AddAsync(StockMovement stockMovement, CancellationToken cancellationToken);
    Task AddRangeAsync(IEnumerable<StockMovement> stockMovements, CancellationToken cancellationToken);

    /// <summary>The movements newest first; <paramref name="fromUtc"/> keeps only those from that moment on (the dashboard needs a few days, not the history).</summary>
    Task<List<StockMovement>> SearchByCompanyAsync(int companyId, string? search, DateTime? fromUtc, CancellationToken cancellationToken);

    /// <summary>One page of the same list and the total of all the pages. A null company id means every company (SuperAdmin).</summary>
    Task<(List<StockMovement> Items, int Total)> SearchPageAsync(int? companyId, string? search, DateTime? fromUtc, DateTime? toUtc, int skip, int take, CancellationToken cancellationToken);

    Task<decimal> GetStockBalanceAsync(int warehouseId, int stockItemId, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);

    Task<StockMovementCards> GetCardsAsync(
        int companyId, DateTime? fromUtc, DateTime? toUtcExclusive, DateTime todayFromUtc, CancellationToken ct);
}