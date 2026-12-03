using Domain.Enums;

namespace Application.StoreMode.Bulk.Dtos.Request;

public class StoreBulkSearchRequest
{
    public List<StoreBulkObjectType> Types { get; set; } = new();
    /// <summary>For documents: the period, whole days.</summary>
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    /// <summary>Part of the number or name.</summary>
    public string? Search { get; set; }
    public bool MarkedOnly { get; set; }
}
