using Application.StoreMode.Dtos.Request;

namespace Application.StoreMode.Dtos.Response;

public class StoreHeldSaleResponse
{
    public int Id { get; set; }
    public string? Title { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public int ItemCount { get; set; }
    public decimal Total { get; set; }
    public int CashierUserId { get; set; }
    public string? CashierName { get; set; }
    public List<HeldCartLine> Lines { get; set; } = new();
    public decimal GeneralDiscount { get; set; }
    public bool GeneralDiscountIsPercent { get; set; }
}
