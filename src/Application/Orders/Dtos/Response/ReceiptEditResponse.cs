namespace Application.Orders.Dtos.Response;

public class ReceiptEditResponse
{
    public int OrderId { get; set; }
    public string? ReceiptNumber { get; set; }
    public decimal TotalAmount { get; set; }
    public string? PaymentMethod { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal ChangeAmount { get; set; }
}
