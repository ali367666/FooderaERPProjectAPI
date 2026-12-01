using Domain.Enums;

namespace Application.StoreMode.Dtos.Request;

public class CreateStoreReturnLineRequest
{
    public int SaleLineId { get; set; }
    public decimal Quantity { get; set; }
    public StoreReturnCondition Condition { get; set; } = StoreReturnCondition.Sellable;

    /// <summary>For a serial / IMEI product: which units come back (as many as the quantity).</summary>
    public List<string>? SerialNumbers { get; set; }
}
