namespace Application.StoreMode.Dtos.Request;

// ---- Purchases -----------------------------------------------------------------------------

public class SaveStorePurchaseRequest
{
    public int SupplierId { get; set; }
    public int WarehouseId { get; set; }
    public string? SupplierInvoiceNo { get; set; }
    public DateTime? PurchaseDate { get; set; }

    /// <summary>When it must be paid; left out it is the purchase date plus the supplier's payment term.</summary>
    public DateTime? DueDate { get; set; }
    public string? Note { get; set; }
    public List<SaveStorePurchaseLineRequest> Lines { get; set; } = new();
}
