namespace Application.Sync.Dtos.Request;

/// <summary>Sent by a restaurant's server to the cloud.</summary>
public class PairServerRequest
{
    public string Code { get; set; } = default!;
    public string ServerName { get; set; } = default!;
}
