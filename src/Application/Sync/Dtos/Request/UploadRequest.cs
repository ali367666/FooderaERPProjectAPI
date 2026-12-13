namespace Application.Sync.Dtos.Request;

public class UploadRequest
{
    public string SchemaVersion { get; set; } = default!;
    public List<UploadChange> Changes { get; set; } = new();
}
