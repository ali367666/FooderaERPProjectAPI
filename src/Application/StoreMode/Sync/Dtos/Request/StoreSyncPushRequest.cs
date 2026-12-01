namespace Application.StoreMode.Sync.Dtos.Request;

public class StoreSyncPushRequest
{
    public string DeviceId { get; set; } = default!;
    public List<StoreSyncOperationRequest> Operations { get; set; } = new();
}
