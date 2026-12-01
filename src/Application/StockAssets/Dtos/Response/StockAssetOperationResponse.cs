namespace Application.StockAssets.Dtos.Response;

public class StockAssetOperationResponse
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public int StockItemId { get; set; }
    public string StockItemName { get; set; } = default!;
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = default!;

    /// <summary>Alış, Artım, Sınma, Xərcə silinmə, ...</summary>
    public string Operation { get; set; } = default!;

    /// <summary>True when the stock grew, false when it dropped.</summary>
    public bool IsIncrease { get; set; }

    public decimal Quantity { get; set; }
    public string? DocumentNo { get; set; }
    public string? UserName { get; set; }
    public string? Note { get; set; }
}
