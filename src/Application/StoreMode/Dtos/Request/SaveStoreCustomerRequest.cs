namespace Application.StoreMode.Dtos.Request;

public class SaveStoreCustomerRequest
{
    public string Name { get; set; } = default!;
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Note { get; set; }

    /// <summary>The most the customer may owe; 0 means no sale on credit.</summary>
    public decimal CreditLimit { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>The customer's own bonus percent; empty means the company's normal percent. Only someone who may adjust bonus can change it.</summary>
    public decimal? BonusPercentOverride { get; set; }

    /// <summary>Own code for the card; left out, one is made (C-000123).</summary>
    public string? Code { get; set; }
}
