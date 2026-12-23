namespace Application.Sync.Dtos.Request;

/// <summary>A change asked for on a restaurant's server, as it is passed to the cloud.</summary>
public class ForwardedRequest
{
    public string Method { get; set; } = default!;
    public string PathAndQuery { get; set; } = default!;
    public string? ContentType { get; set; }
    public byte[] Body { get; set; } = Array.Empty<byte>();
    public int UserId { get; set; }
    public string SchemaVersion { get; set; } = default!;
}
