using Domain.Common;
using Domain.Enums;

namespace Domain.Entities.StoreMode;

/// <summary>
/// The stock ledger. <see cref="Quantity"/> is signed (plus raises stock, minus lowers it) and the
/// balance before and after is kept, so the stock can be re-derived and audited.
/// </summary>
public class StoreStockMovement : CompanyEntity<int>
{
    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = default!;

    public int StoreProductId { get; set; }
    public StoreProduct StoreProduct { get; set; } = default!;

    public StoreStockMovementType Type { get; set; }
    public decimal Quantity { get; set; }
    public decimal BalanceBefore { get; set; }
    public decimal BalanceAfter { get; set; }

    /// <summary>Cost per unit (AZN) at the time of the movement.</summary>
    public decimal UnitCost { get; set; }

    /// <summary>The document behind it ("Sale", "Adjustment"...), its id and number.</summary>
    public string? DocumentType { get; set; }
    public int? DocumentId { get; set; }
    public string? DocumentNo { get; set; }

    public string? Reason { get; set; }
}
