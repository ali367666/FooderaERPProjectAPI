using Domain.Enums;

namespace Application.StoreMode.Bulk.Dtos.Response;

public class StoreBulkResultResponse
{
    public StoreBulkObjectType Type { get; set; }
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string? Message { get; set; }
}
