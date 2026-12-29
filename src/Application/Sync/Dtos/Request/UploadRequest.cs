namespace Application.Sync.Dtos.Request;

public class UploadRequest
{
    public string SchemaVersion { get; set; } = default!;
    /// <summary>The newest data reset the sending server has acted on.</summary>
    public int AppliedResetMarkId { get; set; }
    public List<UploadChange> Changes { get; set; } = new();
}
