namespace Application.StoreMode.Bulk.Dtos.Request;

public class StoreBulkCancelRequest
{
    public List<StoreBulkKey> Items { get; set; } = new();
    public string Reason { get; set; } = string.Empty;
}
