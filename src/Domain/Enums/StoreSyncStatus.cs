namespace Domain.Enums;

/// <summary>Stage of an operation a till device sent for syncing.</summary>
public enum StoreSyncStatus
{
    Pending = 0,
    Syncing = 1,
    Synced = 2,
    /// <summary>Refused for a reason that needs a person (not enough stock, serial gone...); kept with the reason.</summary>
    Conflict = 3,
    /// <summary>Failed for another reason; kept and can be tried again.</summary>
    Failed = 4
}
