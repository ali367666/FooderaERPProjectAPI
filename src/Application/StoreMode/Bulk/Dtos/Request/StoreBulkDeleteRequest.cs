namespace Application.StoreMode.Bulk.Dtos.Request;

public class StoreBulkDeleteRequest
{
    /// <summary>Only objects that carry a deletion mark are deleted.</summary>
    public List<StoreBulkKey> Items { get; set; } = new();
}
