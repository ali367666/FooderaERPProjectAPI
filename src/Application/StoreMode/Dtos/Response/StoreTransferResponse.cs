using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

public class StoreTransferResponse
{
    public int Id { get; set; }
    public string DocumentNo { get; set; } = default!;
    public int FromWarehouseId { get; set; }
    public string FromWarehouseName { get; set; } = default!;
    public int ToWarehouseId { get; set; }
    public string ToWarehouseName { get; set; } = default!;
    public StoreTransferStatus Status { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string? CreatedByName { get; set; }
    public DateTime? ShippedAtUtc { get; set; }
    public string? ShippedByName { get; set; }
    public DateTime? ReceivedAtUtc { get; set; }
    public string? ReceivedByName { get; set; }
    public int LineCount { get; set; }
    public decimal InTransitValue { get; set; }
    public List<StoreTransferLineResponse> Lines { get; set; } = new();
}
