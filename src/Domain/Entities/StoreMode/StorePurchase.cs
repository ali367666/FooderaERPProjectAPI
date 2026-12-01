using Domain.Common;
using Domain.Enums;

namespace Domain.Entities.StoreMode;

/// <summary>
/// Goods received from a supplier. A draft changes nothing; confirming it puts the goods in stock, updates
/// the average cost and adds the amount to what the store owes the supplier.
/// </summary>
public class StorePurchase : CompanyEntity<int>
{
    public string DocumentNo { get; set; } = default!;

    public int StoreSupplierId { get; set; }
    public StoreSupplier StoreSupplier { get; set; } = default!;

    /// <summary>The supplier's own invoice number, for matching the paper document.</summary>
    public string? SupplierInvoiceNo { get; set; }

    public DateTime PurchaseDate { get; set; } = DateTime.UtcNow;
    public DateTime? DueDate { get; set; }

    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = default!;

    public StorePurchaseStatus Status { get; set; } = StorePurchaseStatus.Draft;
    public string? Note { get; set; }

    /// <summary>Sum of the lines after their discounts, VAT included (AZN).</summary>
    public decimal Total { get; set; }
    public decimal VatTotal { get; set; }

    public DateTime? ConfirmedAtUtc { get; set; }
    public int? ConfirmedByUserId { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public int? CancelledByUserId { get; set; }
    public string? CancelReason { get; set; }

    public ICollection<StorePurchaseLine> Lines { get; set; } = new List<StorePurchaseLine>();
}
