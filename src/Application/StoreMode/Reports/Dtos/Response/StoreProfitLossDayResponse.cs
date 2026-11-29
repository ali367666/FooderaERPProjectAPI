namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreProfitLossDayResponse
{
    /// <summary>yyyy-MM-dd (business day).</summary>
    public string Day { get; set; } = default!;
    public decimal Sales { get; set; }
    public decimal GrossProfit { get; set; }
    public decimal Expenses { get; set; }
    public decimal NetIncome { get; set; }
}
