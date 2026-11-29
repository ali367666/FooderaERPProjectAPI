using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

public class StoreSupplierPaymentResponse
{
    public int Id { get; set; }
    public string DocumentNo { get; set; } = default!;
    public DateTime PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public StorePaymentMethod Method { get; set; }
    public string? Reference { get; set; }
    public string? Note { get; set; }
    public decimal Allocated { get; set; }
    public bool IsReversed { get; set; }
    public string? ReverseReason { get; set; }

    /// <summary>The part not tied to any purchase: an advance on the supplier's account.</summary>
    public decimal Advance { get; set; }
    public List<StorePaymentAllocationResponse> Allocations { get; set; } = new();
}
