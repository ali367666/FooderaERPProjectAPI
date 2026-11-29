using Domain.Common;
using Domain.Enums;

namespace Domain.Entities.StoreMode;

/// <summary>
/// A stock count of a warehouse (or one category of it). It records what the system expected and what was
/// counted; stock changes only when the count is confirmed, as adjustment movements for the differences.
/// </summary>
public class StoreInventory : CompanyEntity<int>
{
    public string DocumentNo { get; set; } = default!;

    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = default!;

    /// <summary>When set, only products of this category are counted.</summary>
    public int? CategoryId { get; set; }
    public StoreCategory? Category { get; set; }

    public StoreInventoryStatus Status { get; set; } = StoreInventoryStatus.Draft;
    public string? Note { get; set; }

    public DateTime? ConfirmedAtUtc { get; set; }
    public int? ConfirmedByUserId { get; set; }
    public DateTime? CancelledAtUtc { get; set; }

    public ICollection<StoreInventoryLine> Lines { get; set; } = new List<StoreInventoryLine>();
}
