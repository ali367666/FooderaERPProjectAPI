namespace Infrastructure.Persistence.Repositories.SalesReports;

/// <summary>One gifted order line (the order's number and table come from the order itself).</summary>
public sealed class GiftFact
{
    public int OrderId { get; set; }
    public int MenuItemId { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public DateTime? GiftedAtUtc { get; set; }
    public int? GiftedByUserId { get; set; }
}
