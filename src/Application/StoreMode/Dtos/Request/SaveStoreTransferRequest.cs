namespace Application.StoreMode.Dtos.Request;

// ---- Transfers -----------------------------------------------------------------------------

public class SaveStoreTransferRequest
{
    public int FromWarehouseId { get; set; }
    public int ToWarehouseId { get; set; }
    public string? Note { get; set; }
    public List<SaveStoreTransferLineRequest> Lines { get; set; } = new();
}
