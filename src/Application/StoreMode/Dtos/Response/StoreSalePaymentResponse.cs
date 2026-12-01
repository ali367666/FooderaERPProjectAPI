using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

public class StoreSalePaymentResponse
{
    public StorePaymentMethod Method { get; set; }
    public decimal Amount { get; set; }
    public string? Reference { get; set; }
}
