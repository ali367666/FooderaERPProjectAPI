using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

public class StoreStockMovementResponse
{
    public int Id { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string? CreatedByUserName { get; set; }
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = default!;
    public int ProductId { get; set; }
    public string ProductName { get; set; } = default!;
    public StoreStockMovementType Type { get; set; }
    public string TypeName { get; set; } = default!;
    public decimal Quantity { get; set; }
    public decimal BalanceBefore { get; set; }
    public decimal BalanceAfter { get; set; }
    public decimal UnitCost { get; set; }
    public string? DocumentNo { get; set; }
    public string? Reason { get; set; }
}
