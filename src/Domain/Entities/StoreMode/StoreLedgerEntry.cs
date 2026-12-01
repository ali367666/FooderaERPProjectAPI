using Domain.Common;
using Domain.Enums;

namespace Domain.Entities.StoreMode;

/// <summary>
/// One financial movement on a supplier's (or customer's) account. <see cref="Amount"/> is signed: plus raises
/// what the account owes, minus lowers it. The balance is the sum of the entries and can be re-derived and audited.
/// </summary>
public class StoreLedgerEntry : CompanyEntity<int>
{
    public StoreLedgerPartyType PartyType { get; set; }
    public int PartyId { get; set; }

    public StoreLedgerEntryType Type { get; set; }
    public decimal Amount { get; set; }

    public DateTime EntryDate { get; set; } = DateTime.UtcNow;

    public string? DocumentType { get; set; }
    public int? DocumentId { get; set; }
    public string? DocumentNo { get; set; }
    public string? Note { get; set; }
}
