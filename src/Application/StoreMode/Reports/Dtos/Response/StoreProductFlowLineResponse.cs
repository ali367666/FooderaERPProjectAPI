namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreProductFlowLineResponse
{
    public DateTime CreatedAtUtc { get; set; }
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = default!;
    public string Bucket { get; set; } = default!;
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal Value { get; set; }
    public decimal BalanceAfter { get; set; }
    public string? DocumentType { get; set; }
    public string? DocumentNo { get; set; }
    public string? Reason { get; set; }
}
