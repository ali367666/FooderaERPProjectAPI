using Domain.Common;
using Domain.Entities;

namespace Domain.Entities.WarehouseAndStock;

/// <summary>Current on-hand quantity per warehouse and stock item (one row per company + warehouse + item).</summary>
public class WarehouseStock : CompanyEntity<int>
{
    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = default!;

    public int StockItemId { get; set; }
    public StockItem StockItem { get; set; } = default!;

    public decimal Quantity { get; set; }

    /// <summary>
    /// Concurrency token (the row's own version in PostgreSQL): two orders taking the last cola at the same moment cannot both
    /// succeed — the second one is refused and tries again with the real balance.
    /// </summary>
    public uint RowVersion { get; set; }

    /// <summary>Unit identifier (maps to <see cref="Domain.Enums.UnitOfMeasure"/> values).</summary>
    public int UnitId { get; set; }
}
