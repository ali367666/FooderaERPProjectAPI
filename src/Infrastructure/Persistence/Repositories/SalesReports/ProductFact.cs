namespace Infrastructure.Persistence.Repositories.SalesReports;

/// <summary>How much of one menu item was sold.</summary>
public sealed class ProductFact
{
    public int MenuItemId { get; set; }
    public int Quantity { get; set; }
    public decimal Revenue { get; set; }
}
