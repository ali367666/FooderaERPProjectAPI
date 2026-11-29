using Application.StoreMode.Dtos.Response;
using Domain.Entities.StoreMode;

namespace Application.StoreMode.Stock;

/// <summary>What the handlers split from this feature share.</summary>
public abstract class StoreStockHandlerBase
{
    protected static StoreStockBalanceResponse Map(StoreStockBalance b, Dictionary<(int WarehouseId, int ProductId), decimal>? layerValues = null)
    {
        var p = b.StoreProduct;
        return new StoreStockBalanceResponse
        {
            WarehouseId = b.WarehouseId,
            WarehouseName = b.Warehouse?.Name ?? string.Empty,
            ProductId = b.StoreProductId,
            ProductName = p.Name,
            Sku = p.Sku,
            PrimaryBarcode = p.Barcodes.OrderByDescending(x => x.IsPrimary).Select(x => x.Barcode).FirstOrDefault(),
            Unit = p.Unit,
            Quantity = b.Quantity,
            MinimumStock = p.MinimumStock,
            IsLow = b.Quantity <= p.MinimumStock,
            AverageCost = p.AverageCost,
            Value = layerValues is not null && layerValues.TryGetValue((b.WarehouseId, b.StoreProductId), out var layered)
                ? layered
                : Math.Round(b.Quantity * p.AverageCost, 2, MidpointRounding.AwayFromZero),
        };
    }
}
