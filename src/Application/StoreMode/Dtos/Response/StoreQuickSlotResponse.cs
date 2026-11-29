using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

// ---- Quick slots ---------------------------------------------------------------------------

public class StoreQuickSlotResponse
{
    public int SlotNumber { get; set; }
    public int? ProductId { get; set; }
    public string? ProductName { get; set; }
    public decimal? SalePrice { get; set; }
    public UnitOfMeasure? Unit { get; set; }
    public string? Label { get; set; }
    public string? Color { get; set; }
}
