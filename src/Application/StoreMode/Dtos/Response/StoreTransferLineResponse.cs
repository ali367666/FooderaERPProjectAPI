namespace Application.StoreMode.Dtos.Response;

public class StoreTransferLineResponse
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = default!;
    public bool TracksSerial { get; set; }
    public decimal Quantity { get; set; }
    public decimal ShippedQuantity { get; set; }
    public decimal ReceivedQuantity { get; set; }
    public decimal ShortageQuantity { get; set; }

    /// <summary>Sent and not yet received.</summary>
    public decimal InTransitQuantity { get; set; }
    public List<string> SerialNumbers { get; set; } = new();
    public List<string> ReceivedSerialNumbers { get; set; } = new();
}
