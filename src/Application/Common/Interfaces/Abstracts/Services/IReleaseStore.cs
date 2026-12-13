using Application.Sync.Dtos.Response;

namespace Application.Common.Interfaces.Abstracts.Services;

/// <summary>Cloud: the release that restaurant servers are to move to.</summary>
public interface IReleaseStore
{
    ReleaseResponse Read();
    Stream? OpenPackage();
}
