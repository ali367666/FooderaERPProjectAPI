using Domain.Enums;

namespace Application.StoreMode.Dtos.Request;

public class ConfirmPurchasePayment
{
    public decimal Amount { get; set; }
    public StorePaymentMethod Method { get; set; } = StorePaymentMethod.Cash;
    public string? Reference { get; set; }
}
