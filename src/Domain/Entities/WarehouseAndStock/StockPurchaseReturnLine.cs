using Domain.Common;

namespace Domain.Entities.WarehouseAndStock;

public class StockPurchaseReturnLine : BaseEntity<int>
{
    public int StockPurchaseReturnId { get; set; }
    public StockPurchaseReturn StockPurchaseReturn { get; set; } = default!;

    /// <summary>The purchase line the goods are returned from.</summary>
    public int StockPurchaseLineId { get; set; }
    public StockPurchaseLine StockPurchaseLine { get; set; } = default!;

    public int StockItemId { get; set; }
    public StockItem StockItem { get; set; } = default!;

    public decimal Quantity { get; set; }

    /// <summary>The purchase price per unit (AZN) the credit is worked out at.</summary>
    public decimal UnitPriceAzn { get; set; }
}
