using Domain.Common;
using Domain.Enums;

namespace Domain.Entities.StoreMode;

/// <summary>One physical unit of a serial / IMEI tracked product. The same number can exist only once per company.</summary>
public class StoreSerialUnit : CompanyEntity<int>
{
    public int StoreProductId { get; set; }
    public StoreProduct StoreProduct { get; set; } = default!;

    public string SerialNumber { get; set; } = default!;

    /// <summary>Where the unit is while in stock.</summary>
    public int? WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }

    public StoreSerialStatus Status { get; set; } = StoreSerialStatus.InStock;

    /// <summary>The sale line the unit left on.</summary>
    public int? StoreSaleLineId { get; set; }
    public StoreSaleLine? StoreSaleLine { get; set; }
    public DateTime? SoldAtUtc { get; set; }

    public ICollection<StoreSerialEvent> Events { get; set; } = new List<StoreSerialEvent>();
}
