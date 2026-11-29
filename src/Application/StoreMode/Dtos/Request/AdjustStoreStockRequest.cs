using Domain.Enums;

namespace Application.StoreMode.Dtos.Request;

public class AdjustStoreStockRequest
{
    public int WarehouseId { get; set; }
    public int ProductId { get; set; }

    /// <summary>The movement: AdjustmentIncrease, AdjustmentDecrease, Waste or InternalUse.</summary>
    public StoreStockMovementType Type { get; set; }

    /// <summary>Always positive; the type decides whether stock goes up or down.</summary>
    public decimal Quantity { get; set; }

    /// <summary>Cost per unit (AZN) of what is added; only used by AdjustmentIncrease to refresh the average cost.</summary>
    public decimal? UnitCost { get; set; }

    public string Reason { get; set; } = default!;

    /// <summary>Serial / IMEI numbers: the units added (increase) or taken out (decrease, waste, internal use) of a tracked product.</summary>
    public List<string>? SerialNumbers { get; set; }
}
