using Application.Common.Interfaces.Abstracts.Services;

namespace Infrastructure.Sync;

public class CloudDataGuard : ICloudDataGuard
{
    public bool OwnColumnsOnly { get; set; }
}
