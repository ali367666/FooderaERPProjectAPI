using Domain.Common;
using Domain.Enums;

namespace Domain.Entities.StoreMode;

/// <summary>
/// An operation a till device made offline and sent for syncing. The <see cref="OperationId"/> is unique per company, so a
/// resend never repeats the sale; the entry keeps the outcome and, when refused, the reason (a conflict is never lost silently).
/// </summary>
public class StoreSyncOperation : CompanyEntity<int>
{
    public Guid OperationId { get; set; }

    /// <summary>Which device (browser/till) sent it.</summary>
    public string DeviceId { get; set; } = default!;

    /// <summary>What it is, e.g. "Sale".</summary>
    public string Type { get; set; } = default!;

    public StoreSyncStatus Status { get; set; } = StoreSyncStatus.Pending;
    public int AttemptCount { get; set; }

    /// <summary>When the device made it (its clock).</summary>
    public DateTime? ClientCreatedAtUtc { get; set; }
    public DateTime? ProcessedAtUtc { get; set; }

    /// <summary>The document it produced (sale number) once synced.</summary>
    public string? ResultDocumentNo { get; set; }
    public int? ResultEntityId { get; set; }

    /// <summary>Why it was refused, and what to do about it.</summary>
    public string? Error { get; set; }
}
