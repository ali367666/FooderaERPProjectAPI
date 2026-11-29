namespace Application.StoreMode.Cash.Dtos.Response;

public class StoreExpenseListResponse
{
    /// <summary>The sum of the lines shown, cancelled documents left out.</summary>
    public decimal Total { get; set; }

    /// <summary>The same sum per expense item (cancelled documents left out).</summary>
    public List<StoreExpenseItemTotal> ByItem { get; set; } = new();

    public List<StoreExpenseResponse> Items { get; set; } = new();
}
