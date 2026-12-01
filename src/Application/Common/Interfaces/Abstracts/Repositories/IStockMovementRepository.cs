using Application.StockMovements.Dtos.Response;
using Domain.Entities.WarehouseAndStock;

namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface IStockMovementRepository
{
    Task AddAsync(StockMovement stockMovement, CancellationToken cancellationToken);
    Task AddRangeAsync(IEnumerable<StockMovement> stockMovements, CancellationToken cancellationToken);

    Task<List<StockMovement>> SearchByCompanyAsync(int companyId,string? search,CancellationToken cancellationToken);

    Task<decimal> GetStockBalanceAsync(int warehouseId, int stockItemId, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);

    Task<StockMovementCards> GetCardsAsync(
        int companyId, DateTime? fromUtc, DateTime? toUtcExclusive, DateTime todayFromUtc, CancellationToken ct);
}