namespace Application.StoreMode.Dtos.Request;

public class ReceiveStoreTransferLineRequest
{
    public int LineId { get; set; }
    public decimal Quantity { get; set; }
    public List<string>? SerialNumbers { get; set; }
}
