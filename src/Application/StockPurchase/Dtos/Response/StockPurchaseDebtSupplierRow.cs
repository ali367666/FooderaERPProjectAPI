namespace Application.StockPurchase.Dtos.Response;

public class StockPurchaseDebtSupplierRow
{
    public int CounterpartyId { get; set; }
    public string CounterpartyName { get; set; } = default!;
    public int PurchaseCount { get; set; }
    public decimal NetTotalAzn { get; set; }
    public decimal PaidAzn { get; set; }
    public decimal RemainingAzn { get; set; }
    public decimal OverpaidAzn { get; set; }
}
