using Domain.Common;
using Domain.Enums;

namespace Domain.Entities.StoreMode;

/// <summary>One movement of a customer's bonus (1 bonus = 1 AZN). The balance is the sum of the entries, never an edited number.</summary>
public class StoreBonusEntry : CompanyEntity<int>
{
    public int StoreCustomerId { get; set; }
    public StoreCustomer StoreCustomer { get; set; } = default!;

    public StoreBonusEntryType Type { get; set; }

    /// <summary>Plus adds bonus, minus takes it away.</summary>
    public decimal Amount { get; set; }

    public string? DocumentType { get; set; }
    public int? DocumentId { get; set; }
    public string? DocumentNo { get; set; }
    public string? Note { get; set; }
}
