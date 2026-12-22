namespace Application.Sync.Dtos.Response;

/// <summary>Whether a restaurant's server has a newer version waiting.</summary>
public class UpdateStatusResponse
{
    public string? InstalledVersion { get; set; }

    /// <summary>Downloaded and not installed yet; null when there is nothing to install.</summary>
    public string? AvailableVersion { get; set; }

    /// <summary>The install was asked for and has not started yet.</summary>
    public bool Requested { get; set; }

    /// <summary>The caller sits at the server computer, the only place an install is started from.</summary>
    public bool CanInstallHere { get; set; }
}
