namespace Domain.Enums;

public enum StorePurchaseStatus
{
    /// <summary>Not yet received: changes neither stock nor the supplier's balance.</summary>
    Draft = 0,
    Confirmed = 1,
    Cancelled = 2
}
