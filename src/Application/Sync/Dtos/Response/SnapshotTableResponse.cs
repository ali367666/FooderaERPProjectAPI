namespace Application.Sync.Dtos.Response;

public class SnapshotTableResponse
{
    public string Table { get; set; } = default!;
    public string Hash { get; set; } = default!;

    /// <summary>All the company's rows of the table, as a JSON array.</summary>
    public string Rows { get; set; } = default!;
}
