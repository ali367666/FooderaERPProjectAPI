namespace Application.StoreMode.Dtos.Request;

public class SaveStoreInventoryCountsRequest
{
    public List<StoreInventoryCountLine> Lines { get; set; } = new();
}
