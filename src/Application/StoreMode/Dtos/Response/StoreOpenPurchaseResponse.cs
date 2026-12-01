namespace Application.StoreMode.Dtos.Response;

public class StoreOpenPurchaseResponse
{
    public int PurchaseId { get; set; }
    public string DocumentNo { get; set; } = default!;
    public string? SupplierInvoiceNo { get; set; }
    public DateTime PurchaseDate { get; set; }
    public DateTime DueDate { get; set; }
    public decimal Total { get; set; }
    public decimal Paid { get; set; }
    public decimal Returned { get; set; }
    public decimal Outstanding { get; set; }
    public int DaysOverdue { get; set; }
}
