namespace Domain.Enums;

public enum StoreInventoryStatus
{
    /// <summary>Counting is under way; stock is untouched.</summary>
    Draft = 0,
    Confirmed = 1,
    Cancelled = 2
}
