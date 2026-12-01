using Domain.Common;

namespace Domain.Entities.StoreMode;

public class StorePaymentAllocation : BaseEntity<int>
{
    public int StoreSupplierPaymentId { get; set; }
    public StoreSupplierPayment StoreSupplierPayment { get; set; } = default!;

    public int StorePurchaseId { get; set; }
    public StorePurchase StorePurchase { get; set; } = default!;

    public decimal Amount { get; set; }
}
