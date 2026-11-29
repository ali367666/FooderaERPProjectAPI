namespace Application.StoreMode.Dtos.Request;

public class HeldCartLine
{
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal DiscountAmount { get; set; }
    public List<string>? SerialNumbers { get; set; }
}
