namespace Application.StoreMode.Reports.Dtos.Request;

/// <summary>
/// The grouped sales report: pick the groupings (in order), the columns, and lists of customers / tills / suppliers / products to keep.
/// Groupings: day, customer, register, supplier, product, document. Columns: quantity, turnover, grossTurnover, cost, profit, profitPercent.
/// </summary>
public class StoreSalesMatrixRequest
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    /// <summary>One branch only; empty = every branch the user may see.</summary>
    public int? RestaurantId { get; set; }
    public List<string> GroupBy { get; set; } = new();
    public List<int>? CustomerIds { get; set; }
    public List<int>? RegisterIds { get; set; }
    public List<int>? SupplierIds { get; set; }
    public List<int>? ProductIds { get; set; }

    /// <summary>A column name to sort every level by (descending when <see cref="SortDesc"/>); empty keeps the grouping order.</summary>
    public string? SortBy { get; set; }
    public bool SortDesc { get; set; } = true;
}
