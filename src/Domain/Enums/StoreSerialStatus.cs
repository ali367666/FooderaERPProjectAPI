namespace Domain.Enums;

public enum StoreSerialStatus
{
    InStock = 1,
    Sold = 2,
    WrittenOff = 3,
    /// <summary>Returned by a customer and waiting to be checked; not for sale yet.</summary>
    Inspection = 4,
    /// <summary>Shipped by a transfer and not yet received at the other warehouse.</summary>
    InTransit = 5
}
