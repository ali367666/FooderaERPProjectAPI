using Domain.Enums;

namespace Application.Analytics.Dtos;

/// <summary>What the receipts list can be narrowed by. Every field left empty means "do not filter by this".</summary>
public class SalesReceiptFilter
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }

    /// <summary>One branch of the company; all of them when empty.</summary>
    public int? RestaurantId { get; set; }

    /// <summary>Part of the receipt number, order number, table name or waiter name.</summary>
    public string? Search { get; set; }
    public int? TableId { get; set; }
    public int? WaiterId { get; set; }

    /// <summary>A bill paid in parts matches when any of its parts used the method.</summary>
    public PaymentMethod? PaymentMethod { get; set; }

    /// <summary>The payment bank (Kapital, QR kod…) the card part went through.</summary>
    public int? BankCounterpartyId { get; set; }
    public decimal? MinAmount { get; set; }
    public decimal? MaxAmount { get; set; }

    /// <summary>Time of day (business clock) the bill was paid at, e.g. 08:00 to 12:30. A range past midnight (22:00 to 02:00) works too.</summary>
    public TimeSpan? FromTime { get; set; }
    public TimeSpan? ToTime { get; set; }

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
}
