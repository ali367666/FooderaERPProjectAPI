namespace Application.StoreMode.Dtos.Response;

public class StoreCustomerResponse
{
    public int Id { get; set; }
    public string Code { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Note { get; set; }
    public decimal CreditLimit { get; set; }
    public decimal? BonusPercentOverride { get; set; }

    /// <summary>The bonus percent the screen shows for every customer: the company's normal one.</summary>
    public decimal BonusPercentShown { get; set; }
    public bool IsActive { get; set; }

    /// <summary>What the customer owes the store (from the ledger).</summary>
    public decimal Debt { get; set; }

    /// <summary>Bonus available to spend (from the bonus ledger).</summary>
    public decimal BonusBalance { get; set; }

    /// <summary>Credit still available: limit minus debt (never below zero).</summary>
    public decimal CreditAvailable { get; set; }
}
