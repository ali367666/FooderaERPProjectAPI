using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

public class StoreCustomerPaymentResponse
{
    public int Id { get; set; }
    public string DocumentNo { get; set; } = default!;
    public DateTime CreatedAtUtc { get; set; }
    public decimal Amount { get; set; }
    public StorePaymentMethod Method { get; set; }
    public string? Reference { get; set; }
    public string? Note { get; set; }
    public bool IsReversed { get; set; }
    public string? ReverseReason { get; set; }
}
