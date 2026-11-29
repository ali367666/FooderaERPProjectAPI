namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreSalesMatrixNode
{
    public string Key { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string? Group { get; set; }
    public decimal Quantity { get; set; }
    public decimal Turnover { get; set; }
    public decimal GrossTurnover { get; set; }
    public decimal Cost { get; set; }
    public decimal Profit { get; set; }
    public decimal ProfitPercent { get; set; }
    public List<StoreSalesMatrixNode> Children { get; set; } = new();
}
