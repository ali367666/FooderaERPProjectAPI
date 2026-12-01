using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

public class StoreLedgerEntryResponse
{
    public int Id { get; set; }
    public DateTime EntryDate { get; set; }
    public StoreLedgerEntryType Type { get; set; }
    public string TypeName { get; set; } = default!;

    /// <summary>Plus raises the balance (we owe more), minus lowers it.</summary>
    public decimal Amount { get; set; }
    public decimal RunningBalance { get; set; }
    public string? DocumentType { get; set; }
    public int? DocumentId { get; set; }
    public string? DocumentNo { get; set; }
    public string? Note { get; set; }
}
