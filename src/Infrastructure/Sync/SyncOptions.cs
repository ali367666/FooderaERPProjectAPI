namespace Infrastructure.Sync;

/// <summary>appsettings "Sync".</summary>
public class SyncOptions
{
    /// <summary>Cloud: how many ids one block holds.</summary>
    public int IdBlockSize { get; set; } = 100_000;
}
