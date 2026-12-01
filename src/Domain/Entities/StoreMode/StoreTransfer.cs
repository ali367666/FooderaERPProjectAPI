using Domain.Common;
using Domain.Enums;

namespace Domain.Entities.StoreMode;

/// <summary>
/// Goods moving from one warehouse to another. Once shipped they leave the source stock and are "in transit"
/// until received; sent and received quantities are kept apart so a shortage shows.
/// </summary>
public class StoreTransfer : CompanyEntity<int>
{
    public string DocumentNo { get; set; } = default!;

    public int FromWarehouseId { get; set; }
    public Warehouse FromWarehouse { get; set; } = default!;
    public int ToWarehouseId { get; set; }
    public Warehouse ToWarehouse { get; set; } = default!;

    public StoreTransferStatus Status { get; set; } = StoreTransferStatus.Draft;
    public string? Note { get; set; }

    public DateTime? ShippedAtUtc { get; set; }
    public int? ShippedByUserId { get; set; }
    public DateTime? ReceivedAtUtc { get; set; }
    public int? ReceivedByUserId { get; set; }
    public DateTime? CancelledAtUtc { get; set; }

    public ICollection<StoreTransferLine> Lines { get; set; } = new List<StoreTransferLine>();
}
