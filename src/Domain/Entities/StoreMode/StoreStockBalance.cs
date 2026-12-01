using Domain.Common;

namespace Domain.Entities.StoreMode;

/// <summary>Current quantity of a product in a warehouse; kept in step with the movement ledger.</summary>
public class StoreStockBalance : CompanyEntity<int>
{
    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = default!;

    public int StoreProductId { get; set; }
    public StoreProduct StoreProduct { get; set; } = default!;

    public decimal Quantity { get; set; }

    /// <summary>Concurrency token: two sales taking the same stock at once cannot both succeed.</summary>
    public byte[] RowVersion { get; set; } = default!;
}
