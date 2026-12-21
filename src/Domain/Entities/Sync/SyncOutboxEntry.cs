namespace Domain.Entities.Sync;

/// <summary>Restaurant's server: one changed row waiting to be sent to the cloud. Written by a database trigger.</summary>
public class SyncOutboxEntry
{
    public long Id { get; set; }
    public string TableName { get; set; } = default!;
    public int RowId { get; set; }

    /// <summary>I = added, U = changed, D = deleted.</summary>
    public string Operation { get; set; } = default!;

    public DateTime ChangedAtUtc { get; set; }

    /// <summary>Why the cloud refused it; null while not tried.</summary>
    public string? Error { get; set; }

    public DateTime? RetryAtUtc { get; set; }
}
