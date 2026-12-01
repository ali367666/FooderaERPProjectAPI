using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Notifications.StockLevels;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Repositories;

public class StockAlertRepository : IStockAlertRepository
{
    private readonly AppDbContext _context;

    public StockAlertRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<RestaurantStockLevel?> GetRestaurantLevelAsync(int stockItemId, CancellationToken cancellationToken) =>
        _context.StockItems
            .AsNoTracking()
            .Where(x => x.Id == stockItemId && x.IsActive)
            .Select(x => new RestaurantStockLevel(
                x.CompanyId, x.Name, x.Unit, x.WarehouseStocks.Sum(s => s.Quantity), x.MinimumStock))
            .FirstOrDefaultAsync(cancellationToken);

    public Task<StoreStockLevel?> GetStoreLevelAsync(int productId, int warehouseId, CancellationToken cancellationToken) =>
        _context.StoreStockBalances
            .AsNoTracking()
            .Where(x => x.StoreProductId == productId && x.WarehouseId == warehouseId && x.StoreProduct.IsActive)
            .Select(x => new StoreStockLevel(
                x.StoreProduct.Name, x.Warehouse.Name, x.Quantity, x.StoreProduct.MinimumStock))
            .FirstOrDefaultAsync(cancellationToken);

    public Task<int?> GetStorePurchaseCreatorAsync(int purchaseId, int companyId, CancellationToken cancellationToken) =>
        _context.StorePurchases
            .Where(x => x.Id == purchaseId && x.CompanyId == companyId)
            .Select(x => (int?)x.CreatedByUserId)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<int?> GetStoreTransferCreatorAsync(int transferId, int companyId, CancellationToken cancellationToken) =>
        _context.StoreTransfers
            .Where(x => x.Id == transferId && x.CompanyId == companyId)
            .Select(x => (int?)x.CreatedByUserId)
            .FirstOrDefaultAsync(cancellationToken);
}
