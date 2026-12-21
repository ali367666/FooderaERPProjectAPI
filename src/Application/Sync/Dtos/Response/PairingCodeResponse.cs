namespace Application.Sync.Dtos.Response;

public class PairingCodeResponse
{
    public string Code { get; set; } = default!;
    public DateTime ExpiresAtUtc { get; set; }
}
