using Domain.Enums;

namespace Application.StockWriteOffs.Dtos.Response;

public class StockWriteOffResponse
{
    public int Id { get; set; }
    public DateTime WrittenOffAtUtc { get; set; }
    public int? WrittenOffByUserId { get; set; }
    public string? WrittenOffByUserName { get; set; }
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = default!;
    public int StockItemId { get; set; }
    public string StockItemName { get; set; } = default!;
    public decimal Quantity { get; set; }
    public decimal UnitCostAzn { get; set; }

    /// <summary>Quantity times unit cost: what the loss is worth (AZN).</summary>
    public decimal LossAzn { get; set; }

    public StockWriteOffReason Reason { get; set; }
    public string ReasonName { get; set; } = default!;
    public string? Note { get; set; }
    public int? StockPurchaseId { get; set; }
    public string? PurchaseDocumentNo { get; set; }
    public string UnitName { get; set; } = string.Empty;
}
