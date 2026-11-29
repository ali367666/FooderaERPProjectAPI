using Domain.Enums;

namespace Application.StoreMode.Dtos.Request;

public class CreateStoreSupplierPaymentRequest
{
    public int SupplierId { get; set; }
    public decimal Amount { get; set; }

    /// <summary>Cash, Card or BankTransfer.</summary>
    public StorePaymentMethod Method { get; set; } = StorePaymentMethod.Cash;
    public DateTime? PaymentDate { get; set; }
    public string? Reference { get; set; }
    public string? Note { get; set; }

    /// <summary>Which purchases it pays. Left out, the oldest unpaid purchases are paid first; any excess stays as an advance.</summary>
    public List<StorePaymentAllocationRequest>? Allocations { get; set; }
}
