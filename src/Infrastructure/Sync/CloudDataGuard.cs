using Application.Common.Interfaces.Abstracts.Services;

namespace Infrastructure.Sync;

public class CloudDataGuard : ICloudDataGuard
{
    public bool OfflineEdit { get; set; }
}
