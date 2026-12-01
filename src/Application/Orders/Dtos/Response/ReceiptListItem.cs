namespace Application.Orders.Dtos.Response;

/// <summary>One paid receipt of the list (no order lines; the full receipt is read by its id).</summary>
public class ReceiptListItem
{
    public int Id { get; set; }
    public string OrderNumber { get; set; } = default!;
    public string? ReceiptNumber { get; set; }
    public int RestaurantId { get; set; }
    public string? RestaurantName { get; set; }
    public string? TableName { get; set; }
    public string? WaiterName { get; set; }
    public DateTime PaidAt { get; set; }
    public string? PaymentMethod { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TotalAmount { get; set; }
}
