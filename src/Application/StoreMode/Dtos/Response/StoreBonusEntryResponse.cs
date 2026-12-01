using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

public class StoreBonusEntryResponse
{
    public int Id { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public StoreBonusEntryType Type { get; set; }
    public string TypeName { get; set; } = default!;
    public decimal Amount { get; set; }
    public decimal RunningBalance { get; set; }
    public string? DocumentNo { get; set; }
    public string? Note { get; set; }
}
