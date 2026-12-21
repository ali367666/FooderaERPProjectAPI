namespace Application.Sync.Dtos.Response;

public class SyncStatusResponse
{
    public bool IsLocal { get; set; }
    public bool IsConnected { get; set; }
    public string? CloudUrl { get; set; }
    public int? RestaurantId { get; set; }
    public DateTime? PairedAtUtc { get; set; }
    public DateTime? LastDownloadAtUtc { get; set; }
    public string? LastDownloadError { get; set; }

    /// <summary>Changed rows not yet sent to the cloud.</summary>
    public int PendingChanges { get; set; }

    /// <summary>Changes the cloud refused; they are tried again later.</summary>
    public int FailedChanges { get; set; }

    public string? LastUploadError { get; set; }
}
