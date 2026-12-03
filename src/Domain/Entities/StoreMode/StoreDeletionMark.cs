using Domain.Common;
using Domain.Enums;

namespace Domain.Entities.StoreMode;

/// <summary>An object marked for deletion: the first of the two steps, undone by removing the mark.</summary>
public class StoreDeletionMark : CompanyEntity<int>
{
    public StoreBulkObjectType ObjectType { get; set; }
    public int ObjectId { get; set; }
}
