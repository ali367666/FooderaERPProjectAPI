namespace Domain.Entities.Sync;

/// <summary>Restaurant's server: an id block received from the cloud.</summary>
public class SyncIdRange
{
    public int Id { get; set; }
    public string TableName { get; set; } = default!;
    public int FirstId { get; set; }
    public int LastId { get; set; }

    /// <summary>When the table's counter was moved into this range; null while it is kept as a spare.</summary>
    public DateTime? AppliedAtUtc { get; set; }
}
