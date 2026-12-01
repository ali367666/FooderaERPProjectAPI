namespace Application.StoreMode.Dtos.Request;

public class SaveStoreTransferLineRequest
{
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }

    /// <summary>For a serial / IMEI product: the units to send, as many as the quantity.</summary>
    public List<string>? SerialNumbers { get; set; }
}
