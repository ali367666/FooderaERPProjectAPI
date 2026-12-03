using Domain.Enums;

namespace Application.StoreMode.Bulk.Dtos.Request;

public class StoreBulkKey
{
    public StoreBulkObjectType Type { get; set; }
    public int Id { get; set; }
}
