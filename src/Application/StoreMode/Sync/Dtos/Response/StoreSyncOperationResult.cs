using Domain.Enums;

namespace Application.StoreMode.Sync.Dtos.Response;

public class StoreSyncOperationResult
{
    public Guid OperationId { get; set; }
    public StoreSyncStatus Status { get; set; }
    public string? DocumentNo { get; set; }
    public int? EntityId { get; set; }
    public string? Error { get; set; }
    public int AttemptCount { get; set; }
    public DateTime? ProcessedAtUtc { get; set; }
    public string? DeviceId { get; set; }
    public string? Type { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
