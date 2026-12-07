using Application.StockItem.Dtos.Response;
using Application.StockItem.Dtos.Request;

namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface IStockItemRepository
{
    Task<Domain.Entities.WarehouseAndStock.StockItem?> GetByIdAsync(int id, CancellationToken cancellationToken);
    Task<List<Domain.Entities.WarehouseAndStock.StockItem>> GetByCompanyIdAsync(int companyId, CancellationToken cancellationToken);
    Task<List<Domain.Entities.WarehouseAndStock.StockItem>> GetAllAsync(GetAllStockItemsRequest request, CancellationToken cancellationToken);
    Task AddAsync(Domain.Entities.WarehouseAndStock.StockItem stockItem, CancellationToken cancellationToken);
    void Update(Domain.Entities.WarehouseAndStock.StockItem stockItem);
    void Delete(Domain.Entities.WarehouseAndStock.StockItem stockItem);
    Task<bool> ExistsAsync(int id, CancellationToken cancellationToken);
    Task<bool> BarcodeExistsAsync(string barcode, int companyId, CancellationToken cancellationToken);

    /// <summary>True when anything refers to the item: stock movements, stock on hand, recipes, purchases, requests, write-offs or a menu product.</summary>
    Task<bool> IsInUseAsync(int stockItemId, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);

    Task<StockItemCards> GetCardsAsync(int companyId, CancellationToken ct);

    /// <summary>Unit cost (average, else last purchase price) and minimum of each stock item.</summary>
    Task<Dictionary<int, (decimal UnitCostAzn, decimal MinimumStock)>> GetFiguresAsync(
        IReadOnlyCollection<int> stockItemIds, CancellationToken ct);

    Task<Dictionary<int, decimal>> GetStockQuantitiesAsync(IReadOnlyCollection<int> stockItemIds, CancellationToken ct);
}
