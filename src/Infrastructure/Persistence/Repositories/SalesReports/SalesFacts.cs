using Application.Analytics.Dtos;

namespace Infrastructure.Persistence.Repositories.SalesReports;

/// <summary>
/// Everything the sales report is made from for a stretch of time, as plain additive facts. The facts of a finished business day
/// never change, so they can be kept and reused; the report of any period is built from the facts of its days.
/// </summary>
public sealed class SalesFacts
{
    public List<PaidOrderFact> Orders { get; set; } = new();
    public List<ProductFact> Products { get; set; } = new();
    public List<CategoryFact> Categories { get; set; } = new();
    public List<SalesReportCancellationDto> Cancellations { get; set; } = new();
    public List<GiftFact> Gifts { get; set; } = new();
    public List<ReturnFact> Returns { get; set; } = new();
    public List<ReturnedProductFact> ReturnedProducts { get; set; } = new();
    public List<BankRowFact> BankRows { get; set; } = new();

    /// <summary>Puts the facts of several stretches together; what is counted per item (sold, returned) is added up.</summary>
    public static SalesFacts Merge(IEnumerable<SalesFacts> parts)
    {
        var all = parts.ToList();
        return new SalesFacts
        {
            Orders = all.SelectMany(p => p.Orders).ToList(),
            Products = all.SelectMany(p => p.Products)
                .GroupBy(p => p.MenuItemId)
                .Select(g => new ProductFact { MenuItemId = g.Key, Quantity = g.Sum(x => x.Quantity), Revenue = g.Sum(x => x.Revenue) })
                .ToList(),
            Categories = all.SelectMany(p => p.Categories)
                .GroupBy(c => c.CategoryId)
                .Select(g => new CategoryFact { CategoryId = g.Key, Quantity = g.Sum(x => x.Quantity), Revenue = g.Sum(x => x.Revenue) })
                .ToList(),
            Cancellations = all.SelectMany(p => p.Cancellations).ToList(),
            Gifts = all.SelectMany(p => p.Gifts).ToList(),
            Returns = all.SelectMany(p => p.Returns).ToList(),
            ReturnedProducts = all.SelectMany(p => p.ReturnedProducts)
                .GroupBy(p => p.MenuItemId)
                .Select(g => new ReturnedProductFact { MenuItemId = g.Key, Quantity = g.Sum(x => x.Quantity), Amount = g.Sum(x => x.Amount) })
                .ToList(),
            BankRows = all.SelectMany(p => p.BankRows).ToList(),
        };
    }
}
