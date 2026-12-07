using Application.Common.Interfaces.Abstracts.Repositories;

namespace Application.StockRequests;

/// <summary>A request may only point at warehouses and stock items of its own company.</summary>
internal static class StockRequestReferenceCheck
{
    /// <returns>The reason the references are not acceptable, or null when they are.</returns>
    public static async Task<string?> FindProblemAsync(
        IWarehouseRepository warehouses,
        IStockItemRepository stockItems,
        int companyId,
        int requestingWarehouseId,
        int supplyingWarehouseId,
        IEnumerable<int> stockItemIds,
        CancellationToken cancellationToken)
    {
        foreach (var warehouseId in new[] { requestingWarehouseId, supplyingWarehouseId }.Distinct())
        {
            var warehouse = await warehouses.GetByIdAsync(warehouseId, cancellationToken);
            if (warehouse is null || warehouse.CompanyId != companyId)
                return "Warehouse not found.";
        }

        foreach (var stockItemId in stockItemIds.Distinct())
        {
            var item = await stockItems.GetByIdAsync(stockItemId, cancellationToken);
            if (item is null || item.CompanyId != companyId)
                return "Stock item not found.";
        }

        return null;
    }
}
