namespace Domain.Enums;

/// <summary>State of goods handed back by a customer, which decides whether they go back on the shelf.</summary>
public enum StoreReturnCondition
{
    /// <summary>Fit to sell again: goes back into stock.</summary>
    Sellable = 1,
    /// <summary>Unusable: not restocked, recorded as waste.</summary>
    Waste = 2,
    /// <summary>Needs checking first: not restocked yet.</summary>
    Inspect = 3
}
