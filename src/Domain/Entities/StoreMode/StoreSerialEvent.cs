using Domain.Common;
using Domain.Enums;

namespace Domain.Entities.StoreMode;

/// <summary>The history of a serial unit: received, sold, returned, written off... with the document behind each step.</summary>
public class StoreSerialEvent : BaseEntity<int>
{
    public int StoreSerialUnitId { get; set; }
    public StoreSerialUnit StoreSerialUnit { get; set; } = default!;

    public StoreSerialEventType Type { get; set; }
    public int? WarehouseId { get; set; }
    public string? DocumentType { get; set; }
    public int? DocumentId { get; set; }
    public string? DocumentNo { get; set; }
    public string? Note { get; set; }
}
