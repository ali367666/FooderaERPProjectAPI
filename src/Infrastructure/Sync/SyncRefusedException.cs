namespace Infrastructure.Sync;

/// <summary>A change the cloud will not save; the message is shown on the restaurant's side.</summary>
public class SyncRefusedException : Exception
{
    public SyncRefusedException(string message) : base(message)
    {
    }
}
