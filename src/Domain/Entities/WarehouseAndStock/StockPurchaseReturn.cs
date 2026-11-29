using Domain.Common;

namespace Domain.Entities.WarehouseAndStock;

/// <summary>
/// Goods handed back to the supplier from a purchase. They leave the warehouse and the purchase's
/// cost and debt shrink by their value.
/// </summary>
public class StockPurchaseReturn : CompanyEntity<int>
{
    public int StockPurchaseId { get; set; }
    public StockPurchase StockPurchase { get; set; } = default!;

    public string? Note { get; set; }

    public ICollection<StockPurchaseReturnLine> Lines { get; set; } = new List<StockPurchaseReturnLine>();
}
