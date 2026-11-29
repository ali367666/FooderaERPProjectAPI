namespace Domain.Enums;

public enum StoreTransferStatus
{
    Draft = 0,
    Pending = 1,
    Shipped = 2,
    PartiallyReceived = 3,
    Received = 4,
    Cancelled = 5
}
