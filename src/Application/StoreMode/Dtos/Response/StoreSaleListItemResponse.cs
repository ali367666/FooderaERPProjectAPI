using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

public class StoreSaleListItemResponse
{
    public int Id { get; set; }
    public string DocumentNo { get; set; } = default!;
    public StoreSaleStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string? CashierName { get; set; }
    public string? RegisterName { get; set; }
    public decimal Total { get; set; }
    public int LineCount { get; set; }
    public bool IsWholesale { get; set; }
}
