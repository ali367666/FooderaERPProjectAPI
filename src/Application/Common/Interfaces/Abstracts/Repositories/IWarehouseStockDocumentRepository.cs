using Application.WarehouseStock.Dtos.Response;
using Domain.Entities.WarehouseAndStock;

namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface IWarehouseStockDocumentRepository
{
    Task AddAsync(WarehouseStockDocument document, CancellationToken cancellationToken);

    Task<WarehouseStockDocument?> GetByIdWithLinesAsync(int id, CancellationToken cancellationToken);

    Task<List<WarehouseStockDocument>> SearchByCompanyAsync(int companyId, string? search, CancellationToken cancellationToken);

    /// <summary>One page of the documents (newest first) with the number of lines of each, without loading the lines, and the total of all the pages. A null company id means every company (SuperAdmin).</summary>
    Task<(List<WarehouseStockDocument> Items, Dictionary<int, int> LineCounts, int Total)> SearchPageAsync(
        int? companyId, string? search, int? warehouseId, DateTime? fromUtc, DateTime? toUtc, int skip, int take, CancellationToken cancellationToken);

    Task<List<WarehouseStockDocument>> GetByWarehouseIdAsync(int warehouseId, CancellationToken cancellationToken);

    void Update(WarehouseStockDocument document);

    void Remove(WarehouseStockDocument document);

    Task SaveChangesAsync(CancellationToken cancellationToken);

    Task<WarehouseDocumentCards> GetCardsAsync(int companyId, CancellationToken ct);
}
