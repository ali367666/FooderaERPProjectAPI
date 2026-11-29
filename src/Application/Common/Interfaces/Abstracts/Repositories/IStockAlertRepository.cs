using Application.Notifications.StockLevels;

namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface IStockAlertRepository
{
    Task<RestaurantStockLevel?> GetRestaurantLevelAsync(int stockItemId, CancellationToken cancellationToken);

    Task<StoreStockLevel?> GetStoreLevelAsync(int productId, int warehouseId, CancellationToken cancellationToken);

    Task<int?> GetStorePurchaseCreatorAsync(int purchaseId, int companyId, CancellationToken cancellationToken);

    Task<int?> GetStoreTransferCreatorAsync(int transferId, int companyId, CancellationToken cancellationToken);
}
