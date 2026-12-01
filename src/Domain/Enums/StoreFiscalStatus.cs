namespace Domain.Enums;

/// <summary>Where a sale (store or restaurant) stands with the fiscal device.</summary>
public enum StoreFiscalStatus
{
    /// <summary>The company does not use a fiscal device.</summary>
    NotRequired = 0,
    /// <summary>Waiting to be sent to the device.</summary>
    Pending = 1,
    /// <summary>The device confirmed it and gave a fiscal receipt number.</summary>
    Confirmed = 2,
    /// <summary>The device refused or could not be reached; the sale stands and can be sent again.</summary>
    Failed = 3,
    /// <summary>No integration exists for the branch's device: the receipt is not a fiscal one.</summary>
    NotSupported = 4
}
