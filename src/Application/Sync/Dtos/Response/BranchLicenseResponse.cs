namespace Application.Sync.Dtos.Response;

public class BranchLicenseResponse
{
    /// <summary>A key for what has been paid; null when there is nothing to give.</summary>
    public string? LicenseKey { get; set; }
}
