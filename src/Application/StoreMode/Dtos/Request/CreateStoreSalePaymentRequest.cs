using Domain.Enums;

namespace Application.StoreMode.Dtos.Request;

public class CreateStoreSalePaymentRequest
{
    public StorePaymentMethod Method { get; set; }

    /// <summary>For cash this is the amount handed over, change included.</summary>
    public decimal Amount { get; set; }
    public string? Reference { get; set; }
}
