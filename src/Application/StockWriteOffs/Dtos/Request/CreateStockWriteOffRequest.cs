using Domain.Enums;

namespace Application.StockWriteOffs.Dtos.Request;

/// <summary>Takes goods out of a warehouse as waste, spoiled or broken (e.g. 10 of the 20 kg of meat delivered).</summary>
public class CreateStockWriteOffRequest
{
    public int WarehouseId { get; set; }
    public int StockItemId { get; set; }
    public decimal Quantity { get; set; }
    public StockWriteOffReason Reason { get; set; } = StockWriteOffReason.Waste;
    public string? Note { get; set; }

    /// <summary>Optional: the purchase the goods came from. Its debt stays as it is.</summary>
    public int? StockPurchaseId { get; set; }
}
