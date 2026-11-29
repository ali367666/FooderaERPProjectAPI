using Application.StoreMode.Dtos.Response;

namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreStockReportResponse
{
    public decimal TotalValue { get; set; }
    public int LowStockCount { get; set; }
    public List<StoreStockBalanceResponse> Rows { get; set; } = new();
    public List<StoreStockBalanceResponse> BelowMinimum { get; set; } = new();
    public List<StoreReportRow> ByWarehouse { get; set; } = new();

    /// <summary>Movements in the period by kind: purchases, sales, transfers, waste, adjustments...</summary>
    public List<StoreReportRow> MovementsByType { get; set; } = new();
}
