using System.Text.Json;

namespace Application.StoreMode.Sync.Dtos.Request;

public class StoreSyncOperationRequest
{
    /// <summary>The operation's own id (for a sale: the sale's OperationId); the server never handles the same one twice.</summary>
    public Guid OperationId { get; set; }

    /// <summary>"Sale".</summary>
    public string Type { get; set; } = "Sale";

    /// <summary>When the till made it (its clock).</summary>
    public DateTime? CreatedAtUtc { get; set; }

    public JsonElement Payload { get; set; }
}
