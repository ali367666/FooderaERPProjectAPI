namespace Application.Sync.Dtos.Response;

public class IdBlockResponse
{
    public string Table { get; set; } = default!;
    public int FirstId { get; set; }
    public int LastId { get; set; }
}
