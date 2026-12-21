using Application.Sync.Dtos.Response;

namespace Application.Common.Interfaces.Abstracts.Services;

/// <summary>Restaurant: fetched releases, waiting to be installed outside working hours.</summary>
public interface IUpdateInbox
{
    /// <summary>False when this installation does not update itself.</summary>
    bool IsEnabled { get; }

    /// <summary>Newer than what is installed and not fetched yet.</summary>
    bool Wants(ReleaseResponse release);

    Task SaveAsync(ReleaseResponse release, Stream package, CancellationToken cancellationToken);
}
