namespace Application.Sync.Dtos.Response;

public class ForwardedResponse
{
    public int StatusCode { get; set; }
    public string? ContentType { get; set; }
    public byte[] Body { get; set; } = Array.Empty<byte>();
    public bool IsSuccess => StatusCode is >= 200 and < 300;
}
