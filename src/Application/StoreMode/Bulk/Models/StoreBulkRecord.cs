using Domain.Enums;

namespace Application.StoreMode.Bulk.Models;

/// <summary>A found object. <c>BlockReason</c> says why it cannot be deleted; null when it can.</summary>
public class StoreBulkRecord
{
    public StoreBulkObjectType Type { get; set; }
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime? DateUtc { get; set; }
    public string? Status { get; set; }
    public decimal? Amount { get; set; }
    /// <summary>The document can be cancelled by its own rules (a posted document that is still in effect).</summary>
    public bool CanCancel { get; set; }
    public string? BlockReason { get; set; }
    public bool IsMarked { get; set; }
}
