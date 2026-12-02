namespace Application.StoreMode.Bulk.Dtos.Request;

public class StoreBulkMarkRequest
{
    public List<StoreBulkKey> Items { get; set; } = new();
    /// <summary>True marks for deletion, false removes the mark.</summary>
    public bool Mark { get; set; }
}
