using Domain.Enums;

namespace Infrastructure.Persistence.Repositories.SalesReports;

/// <summary>One paid order as the sales report needs it: ids instead of names (names are read fresh when the report is built).</summary>
public sealed class PaidOrderFact
{
    public int Id { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public PaymentMethod? PaymentMethod { get; set; }
    public int WaiterId { get; set; }
    public decimal? ServiceChargeAmount { get; set; }
    public int TableId { get; set; }
    public string OrderNumber { get; set; } = "";
    public string? ReceiptNumber { get; set; }
    public int? GuestCount { get; set; }
    public DateTime OpenedAt { get; set; }
    public DateTime? PaidAt { get; set; }

    /// <summary>What was paid by each method: a bill paid in parts counts each part under its own method.</summary>
    public decimal Cash { get; set; }
    public decimal Card { get; set; }
    public decimal Credit { get; set; }

    /// <summary>The bank of each card part (null = none given), in the order the parts were read.</summary>
    public List<int?> BankIds { get; set; } = new();
}
