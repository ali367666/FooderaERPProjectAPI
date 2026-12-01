namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreCostLayerResponse
{
    public int Id { get; set; }
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = default!;
    public int ProductId { get; set; }
    public string ProductName { get; set; } = default!;
    public DateTime ReceivedAtUtc { get; set; }
    public decimal OriginalQuantity { get; set; }
    public decimal RemainingQuantity { get; set; }
    public decimal UnitCost { get; set; }

    /// <summary>What is left of the layer times its cost (AZN).</summary>
    public decimal Value { get; set; }
    public string? DocumentType { get; set; }
    public string? DocumentNo { get; set; }
    public bool IsOpeningBalance { get; set; }
}
