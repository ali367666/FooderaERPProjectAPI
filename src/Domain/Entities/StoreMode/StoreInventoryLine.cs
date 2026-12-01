using Domain.Common;

namespace Domain.Entities.StoreMode;

public class StoreInventoryLine : BaseEntity<int>
{
    public int StoreInventoryId { get; set; }
    public StoreInventory StoreInventory { get; set; } = default!;

    public int StoreProductId { get; set; }
    public StoreProduct StoreProduct { get; set; } = default!;

    /// <summary>What the system held when the count was opened.</summary>
    public decimal ExpectedQuantity { get; set; }

    /// <summary>What was counted; null until someone enters it (such a line is left unchanged on confirmation).</summary>
    public decimal? CountedQuantity { get; set; }

    /// <summary>Counted minus expected, worked out when the count is confirmed.</summary>
    public decimal Difference { get; set; }

    /// <summary>Cost per unit (AZN) when confirmed, so the value of the difference keeps its meaning.</summary>
    public decimal UnitCost { get; set; }
    public string? Reason { get; set; }
}
