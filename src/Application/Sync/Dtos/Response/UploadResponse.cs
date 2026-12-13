namespace Application.Sync.Dtos.Response;

public class UploadResponse
{
    /// <summary>Changes the cloud could not take; everything else in the request is saved.</summary>
    public List<RejectedChange> Rejected { get; set; } = new();
}
