namespace Application.StoreMode.Dtos.Response;

public class StoreSupplierResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = default!;
    public string? LegalName { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? TaxNumber { get; set; }
    public string? Note { get; set; }
    public int PaymentTermDays { get; set; }
    public bool IsActive { get; set; }

    /// <summary>What the store owes the supplier (from the ledger); negative means the supplier owes the store (an advance).</summary>
    public decimal Balance { get; set; }
}
