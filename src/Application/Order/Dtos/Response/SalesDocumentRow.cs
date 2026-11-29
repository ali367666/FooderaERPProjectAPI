namespace Application.Order.Dtos.Response;

public class SalesDocumentRow
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public int RestaurantId { get; set; }
    public string RestaurantName { get; set; } = default!;
    public string Number { get; set; } = default!;
    public string OrderNumber { get; set; } = default!;
    /// <summary>Paid time, else when it was closed or opened.</summary>
    public DateTime DateUtc { get; set; }
    public int TableId { get; set; }
    public string TableName { get; set; } = default!;
    public string WaiterName { get; set; } = default!;
    public decimal TotalAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal CashAmount { get; set; }
    public decimal CardAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public decimal ReturnedAmount { get; set; }
    /// <summary>Paid or Cancelled.</summary>
    public string Status { get; set; } = default!;
    public string? ProcessedByUserName { get; set; }
}
