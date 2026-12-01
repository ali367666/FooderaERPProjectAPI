using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

public class StorePaymentTotalResponse
{
    public StorePaymentMethod Method { get; set; }
    public decimal Amount { get; set; }
}
