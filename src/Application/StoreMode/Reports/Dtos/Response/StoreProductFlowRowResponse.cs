namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreProductFlowRowResponse
{
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = default!;
    public int ProductId { get; set; }
    public string ProductName { get; set; } = default!;
    public string? Barcode { get; set; }
    public int? CategoryId { get; set; }
    public string? CategoryName { get; set; }

    public StoreProductFlowFigure Opening { get; set; } = new();

    /// <summary>Keyed by <see cref="StoreProductFlowHandlerBase.Buckets"/>: purchase, sale, saleReturn, purchaseReturn, transferIn, transferOut, adjustUp, adjustDown, waste, internalUse.</summary>
    public Dictionary<string, StoreProductFlowFigure> Moves { get; set; } = new();

    public StoreProductFlowFigure Closing { get; set; } = new();
}
