using Domain.Common;

namespace Domain.Entities.StoreMode;

/// <summary>A supplier card. What the store owes it is worked out from the ledger, never typed in as one number.</summary>
public class StoreSupplier : CompanyEntity<int>
{
    public string Name { get; set; } = default!;
    public string? LegalName { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? TaxNumber { get; set; }
    public string? Note { get; set; }

    /// <summary>Days after a purchase when it is due; used by the overdue and aging reports.</summary>
    public int PaymentTermDays { get; set; }

    public bool IsActive { get; set; } = true;
}
