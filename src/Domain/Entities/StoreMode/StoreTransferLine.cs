using Domain.Common;

namespace Domain.Entities.StoreMode;

public class StoreTransferLine : BaseEntity<int>
{
    public int StoreTransferId { get; set; }
    public StoreTransfer StoreTransfer { get; set; } = default!;

    public int StoreProductId { get; set; }
    public StoreProduct StoreProduct { get; set; } = default!;

    /// <summary>What was asked to move.</summary>
    public decimal Quantity { get; set; }
    public decimal ShippedQuantity { get; set; }
    public decimal ReceivedQuantity { get; set; }

    /// <summary>What never arrived, noted when the transfer is closed with a shortage.</summary>
    public decimal ShortageQuantity { get; set; }

    /// <summary>IMEI / serial numbers sent (for tracked products), comma separated.</summary>
    public string? SerialNumbers { get; set; }

    /// <summary>Serial numbers already received, comma separated.</summary>
    public string? ReceivedSerialNumbers { get; set; }

    /// <summary>The product's cost per unit when shipped.</summary>
    public decimal UnitCost { get; set; }
}
