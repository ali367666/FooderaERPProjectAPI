namespace Application.Sync.Dtos.Response;

public class ReleaseResponse
{
    /// <summary>release.json exactly as signed; null when there is no release.</summary>
    public string? Manifest { get; set; }

    /// <summary>Base64 signature of <see cref="Manifest"/>, made on the developer's computer.</summary>
    public string? Signature { get; set; }
}
