namespace Infrastructure.Sync.Updates;

/// <summary>appsettings "Updates".</summary>
public class UpdateOptions
{
    /// <summary>Cloud: the folder holding release.json, release.sig and package.zip.</summary>
    public string? Path { get; set; }

    /// <summary>Restaurant: where a fetched release waits for the nightly update task.</summary>
    public string? InboxPath { get; set; }

    /// <summary>Restaurant: the file naming the installed version.</summary>
    public string? VersionFile { get; set; }

    /// <summary>Restaurant: how often to look for a newer release.</summary>
    public int CheckMinutes { get; set; } = 30;
}
