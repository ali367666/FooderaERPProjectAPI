using Application.StoreMode.Dtos.Request;

namespace Application.StoreMode.Extras;

/// <summary>What <c>StoreHeldSale.CartJson</c> holds. Baskets saved earlier are a bare array of lines.</summary>
public class HeldCart
{
    public List<HeldCartLine> Lines { get; set; } = new();
    public decimal GeneralDiscount { get; set; }
    public bool GeneralDiscountIsPercent { get; set; }
}
