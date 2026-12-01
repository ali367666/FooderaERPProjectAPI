namespace Application.StoreMode.Dtos.Request;

public class ReceiveStoreTransferRequest
{
    public List<ReceiveStoreTransferLineRequest> Lines { get; set; } = new();

    /// <summary>True: what has not arrived is written down as a shortage and the transfer is closed.</summary>
    public bool CloseWithShortage { get; set; }
}
