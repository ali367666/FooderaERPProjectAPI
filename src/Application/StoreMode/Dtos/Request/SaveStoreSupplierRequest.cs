namespace Application.StoreMode.Dtos.Request;

// ---- Suppliers and the ledger --------------------------------------------------------------

public class SaveStoreSupplierRequest
{
    public string Name { get; set; } = default!;
    public string? LegalName { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? TaxNumber { get; set; }
    public string? Note { get; set; }
    public int PaymentTermDays { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>What the store already owed the supplier before using the system (new supplier only; recorded in the ledger).</summary>
    public decimal? OpeningBalance { get; set; }
}
