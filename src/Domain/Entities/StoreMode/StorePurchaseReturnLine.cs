using Domain.Common;

namespace Domain.Entities.StoreMode;

public class StorePurchaseReturnLine : BaseEntity<int>
{
    public int StorePurchaseReturnId { get; set; }
    public StorePurchaseReturn StorePurchaseReturn { get; set; } = default!;

    public int StorePurchaseLineId { get; set; }
    public StorePurchaseLine StorePurchaseLine { get; set; } = default!;

    public int StoreProductId { get; set; }
    public string ProductName { get; set; } = default!;
    public decimal Quantity { get; set; }
    public decimal UnitAmount { get; set; }
    public decimal Amount { get; set; }
}
