using Domain.Common;
using Domain.Enums;

namespace Domain.Entities.StoreMode;

public class StoreSaleReturnLine : BaseEntity<int>
{
    public int StoreSaleReturnId { get; set; }
    public StoreSaleReturn StoreSaleReturn { get; set; } = default!;

    public int StoreSaleLineId { get; set; }
    public StoreSaleLine StoreSaleLine { get; set; } = default!;

    public int StoreProductId { get; set; }
    public string ProductName { get; set; } = default!;

    public decimal Quantity { get; set; }

    /// <summary>What one unit is worth back: the line's total after discount divided by its quantity.</summary>
    public decimal UnitAmount { get; set; }
    public decimal Amount { get; set; }
    public decimal UnitCost { get; set; }

    public StoreReturnCondition Condition { get; set; } = StoreReturnCondition.Sellable;
}
