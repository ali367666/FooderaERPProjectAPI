namespace Application.StockPurchase.Dtos.Response;

/// <summary>
/// The goods-received costs as a report: per approved purchase what it cost, what was handed back, who paid
/// what and when, and what is still owed - plus totals overall and per supplier.
/// </summary>
public class StockPurchaseDebtReportResponse
{
    public decimal TotalAzn { get; set; }
    public decimal ReturnedAzn { get; set; }
    public decimal NetTotalAzn { get; set; }
    public decimal PaidAzn { get; set; }
    public decimal RemainingAzn { get; set; }
    public decimal OverpaidAzn { get; set; }

    public List<StockPurchaseDebtSupplierRow> Suppliers { get; set; } = new();
    public List<StockPurchaseDebtRow> Purchases { get; set; } = new();
}
