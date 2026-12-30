namespace Application.Common.Interfaces.Abstracts.Services;

/// <summary>For the current request on a paired restaurant server: what may be written.</summary>
public interface ICloudDataGuard
{
    /// <summary>The menu or a hall is being changed here because the cloud cannot be reached: it must be sent up later.</summary>
    bool OfflineEdit { get; set; }
}
