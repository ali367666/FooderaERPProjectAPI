namespace Application.Sync.Dtos.Request;

public class SecurityAlertRequest
{
    public string What { get; set; } = default!;
    public string? IpAddress { get; set; }
}
