using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

public class StoreInventoryResponse
{
    public int Id { get; set; }
    public string DocumentNo { get; set; } = default!;
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = default!;
    public int? CategoryId { get; set; }
    public string? CategoryName { get; set; }
    public StoreInventoryStatus Status { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
    public string? ConfirmedByName { get; set; }
    public int LineCount { get; set; }
    public int CountedCount { get; set; }
    public int DifferenceCount { get; set; }

    /// <summary>Surplus value (plus) and shortage value (minus) of the differences, in AZN.</summary>
    public decimal SurplusValue { get; set; }
    public decimal ShortageValue { get; set; }
    public List<StoreInventoryLineResponse> Lines { get; set; } = new();
}
