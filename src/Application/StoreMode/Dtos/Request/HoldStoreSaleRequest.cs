namespace Application.StoreMode.Dtos.Request;

// ---- Held sales ----------------------------------------------------------------------------

public class HoldStoreSaleRequest
{
    public int StoreCashRegisterId { get; set; }
    public string? Title { get; set; }
    public List<HeldCartLine> Lines { get; set; } = new();
    /// <summary>The discount on the whole receipt as typed: an amount, or a percentage.</summary>
    public decimal GeneralDiscount { get; set; }
    public bool GeneralDiscountIsPercent { get; set; }
}
