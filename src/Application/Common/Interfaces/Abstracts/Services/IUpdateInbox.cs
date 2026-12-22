using Application.Sync.Dtos.Response;

namespace Application.Common.Interfaces.Abstracts.Services;

/// <summary>Restaurant: fetched releases, waiting until someone at the server installs them, or a week has passed.</summary>
public interface IUpdateInbox
{
    /// <summary>False when this installation does not update itself.</summary>
    bool IsEnabled { get; }

    /// <summary>Newer than what is installed and not fetched yet.</summary>
    bool Wants(ReleaseResponse release);

    Task SaveAsync(ReleaseResponse release, Stream package, CancellationToken cancellationToken);

    UpdateStatusResponse ReadStatus();

    /// <summary>Asks the update task, which has the rights this service does not, to install what is waiting.</summary>
    void RequestInstall();
}
