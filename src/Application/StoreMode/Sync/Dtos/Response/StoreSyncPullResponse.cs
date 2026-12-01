using Application.StoreMode.Dtos.Response;

namespace Application.StoreMode.Sync.Dtos.Response;

public class StoreSyncPullResponse
{
    public DateTime ServerTimeUtc { get; set; }
    public StoreSettingsResponse Settings { get; set; } = default!;
    public List<StoreProductResponse> Products { get; set; } = new();
}
