using Domain.Common;
using Domain.Enums;

namespace Domain.Entities.StoreMode;

public class StoreSalePayment : BaseEntity<int>
{
    public int StoreSaleId { get; set; }
    public StoreSale StoreSale { get; set; } = default!;

    public StorePaymentMethod Method { get; set; }
    public decimal Amount { get; set; }
    public string? Reference { get; set; }
}
