namespace Domain.Entities.Sync;

/// <summary>Restaurant's server: which cloud and branch it is paired with (at most one row).</summary>
public class SyncState
{
    public int Id { get; set; }
    public string CloudUrl { get; set; } = default!;

    /// <summary>The token of this server, encrypted with the installation's data protection keys.</summary>
    public string ProtectedToken { get; set; } = default!;

    /// <summary>The cloud's key for this company's staff codes, encrypted; see IStaffSecretHasher.</summary>
    public string? ProtectedStaffKey { get; set; }

    // Named "Cloud…" on purpose: they are not links to rows of this database.
    public int BranchServerId { get; set; }
    public int CloudCompanyId { get; set; }
    public int CloudRestaurantId { get; set; }
    public DateTime PairedAtUtc { get; set; }

    /// <summary>JSON: table → hash of the content received last.</summary>
    public string TableHashes { get; set; } = "{}";

    /// <summary>The newest <see cref="DataResetMark"/> of the cloud this server has acted on.</summary>
    public int AppliedResetMarkId { get; set; }

    public DateTime? LastDownloadAtUtc { get; set; }

    /// <summary>Why the last download failed; null after a successful one.</summary>
    public string? LastDownloadError { get; set; }

    public string? LastUploadError { get; set; }
}
