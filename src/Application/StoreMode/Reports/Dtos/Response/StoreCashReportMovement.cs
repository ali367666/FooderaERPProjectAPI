using Domain.Enums;

namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreCashReportMovement
{
    public int Id { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string RegisterName { get; set; } = default!;
    public StoreCashMovementType Type { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = default!;
    public string? UserName { get; set; }
}
