using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

public class StoreInventoryLineResponse
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = default!;
    public string? Barcode { get; set; }
    public UnitOfMeasure Unit { get; set; }
    public decimal ExpectedQuantity { get; set; }
    public decimal? CountedQuantity { get; set; }

    /// <summary>Counted minus expected (shown live while counting, fixed once confirmed).</summary>
    public decimal Difference { get; set; }
    public decimal UnitCost { get; set; }
    public decimal DifferenceValue { get; set; }
    public string? Reason { get; set; }
}
