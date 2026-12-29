namespace Application.Sync.Dtos.Request;

public class SnapshotRequest
{
    /// <summary>The newest migration the asking server knows; both sides must have the same tables.</summary>
    public string SchemaVersion { get; set; } = default!;

    /// <summary>Table → hash of the content received last time. Tables that did not change are not sent again.</summary>
    public Dictionary<string, string> Hashes { get; set; } = new();

    /// <summary>First download: also send what the cloud already has of this branch (stock, open documents).</summary>
    public bool IncludeBranchData { get; set; }

    /// <summary>The newest data reset the asking server has acted on.</summary>
    public int AppliedResetMarkId { get; set; }
}
