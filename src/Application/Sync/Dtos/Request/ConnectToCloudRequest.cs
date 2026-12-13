namespace Application.Sync.Dtos.Request;

/// <summary>Typed on the restaurant's server.</summary>
public class ConnectToCloudRequest
{
    public string CloudUrl { get; set; } = default!;
    public string Code { get; set; } = default!;
    public string ServerName { get; set; } = default!;
}
