using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

public class StoreCashMovementResponse
{
    public int Id { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public StoreCashMovementType Type { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = default!;
    public string? CreatedByUserName { get; set; }
}
