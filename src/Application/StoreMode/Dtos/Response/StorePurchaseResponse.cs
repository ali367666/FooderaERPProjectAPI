using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

public class StorePurchaseResponse
{
    public int Id { get; set; }
    public string DocumentNo { get; set; } = default!;
    public int SupplierId { get; set; }
    public string SupplierName { get; set; } = default!;
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = default!;
    public string? SupplierInvoiceNo { get; set; }
    public DateTime PurchaseDate { get; set; }
    public DateTime? DueDate { get; set; }
    public StorePurchaseStatus Status { get; set; }
    public string? Note { get; set; }
    public decimal Total { get; set; }
    public decimal VatTotal { get; set; }
    public decimal Paid { get; set; }
    public decimal Returned { get; set; }

    /// <summary>Total minus returns minus payments (never below zero).</summary>
    public decimal Outstanding { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string? CreatedByName { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
    public string? ConfirmedByName { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public string? CancelReason { get; set; }
    public List<StorePurchaseLineResponse> Lines { get; set; } = new();
    public List<StorePurchaseReturnResponse> Returns { get; set; } = new();
}
