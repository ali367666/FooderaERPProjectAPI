namespace Infrastructure.Persistence.Repositories.SalesReports;

/// <summary>How much of one menu item was given back.</summary>
public sealed class ReturnedProductFact
{
    public int MenuItemId { get; set; }
    public int Quantity { get; set; }
    public decimal Amount { get; set; }
}
