namespace Infrastructure.Persistence.Repositories.SalesReports;

/// <summary>How much was sold from one menu category.</summary>
public sealed class CategoryFact
{
    public int CategoryId { get; set; }
    public int Quantity { get; set; }
    public decimal Revenue { get; set; }
}
