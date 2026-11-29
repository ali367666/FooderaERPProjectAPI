using Domain.Common;

namespace Domain.Entities.StoreMode;

/// <summary>A customer card: found by phone or code at the till; carries the credit limit. Debt and bonus come from their ledgers.</summary>
public class StoreCustomer : CompanyEntity<int>
{
    /// <summary>Short code for the card (printed or typed at the till); unique within the company.</summary>
    public string Code { get; set; } = default!;

    public string Name { get; set; } = default!;
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Note { get; set; }

    /// <summary>The most the customer may owe the store; 0 means no sale on credit.</summary>
    public decimal CreditLimit { get; set; }

    /// <summary>This customer's own bonus percent (e.g. a VIP); null means the company's normal percent applies.</summary>
    public decimal? BonusPercentOverride { get; set; }

    public bool IsActive { get; set; } = true;
}
