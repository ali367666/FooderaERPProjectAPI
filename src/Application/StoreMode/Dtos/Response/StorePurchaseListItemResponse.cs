using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

public class StorePurchaseListItemResponse
{
    public int Id { get; set; }
    public string DocumentNo { get; set; } = default!;
    public string SupplierName { get; set; } = default!;
    public string? SupplierInvoiceNo { get; set; }
    public DateTime PurchaseDate { get; set; }
    public StorePurchaseStatus Status { get; set; }
    public decimal Total { get; set; }
    public decimal Paid { get; set; }
    public decimal Outstanding { get; set; }

    /// <summary>A draft waits from the moment it is written until it is confirmed (OK).</summary>
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
}
