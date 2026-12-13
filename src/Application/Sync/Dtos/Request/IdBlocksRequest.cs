namespace Application.Sync.Dtos.Request;

/// <summary>Tables whose spare block has been used up.</summary>
public class IdBlocksRequest
{
    public List<string> Tables { get; set; } = new();
}
