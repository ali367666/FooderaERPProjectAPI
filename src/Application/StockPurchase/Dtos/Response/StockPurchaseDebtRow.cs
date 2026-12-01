namespace Application.StockPurchase.Dtos.Response;

public class StockPurchaseDebtRow
{
    public int PurchaseId { get; set; }
    public string DocumentNo { get; set; } = default!;
    public string? SupplierInvoiceNo { get; set; }
    public DateTime PurchaseDate { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public int CounterpartyId { get; set; }
    public string CounterpartyName { get; set; } = default!;
    public string WarehouseName { get; set; } = default!;

    /// <summary>Who recorded the purchase.</summary>
    public int? CreatedByUserId { get; set; }
    public string? CreatedByUserName { get; set; }

    public decimal TotalAzn { get; set; }
    public decimal ReturnedAzn { get; set; }
    public decimal NetTotalAzn { get; set; }
    public decimal PaidAzn { get; set; }
    public decimal RemainingAzn { get; set; }
    public decimal OverpaidAzn { get; set; }

    public List<StockPurchasePaymentResponse> Payments { get; set; } = new();
    public List<StockPurchaseReturnResponse> Returns { get; set; } = new();
}
