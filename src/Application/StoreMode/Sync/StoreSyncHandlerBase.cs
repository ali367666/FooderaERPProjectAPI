using Application.StoreMode.Sync.Dtos.Response;
using Domain.Entities.StoreMode;

namespace Application.StoreMode.Sync;

/// <summary>What the handlers split from this feature share.</summary>
public abstract class StoreSyncHandlerBase
{
    protected static StoreSyncOperationResult Map(StoreSyncOperation o) => new()
    {
        OperationId = o.OperationId,
        Status = o.Status,
        DocumentNo = o.ResultDocumentNo,
        EntityId = o.ResultEntityId,
        Error = o.Error,
        AttemptCount = o.AttemptCount,
        ProcessedAtUtc = o.ProcessedAtUtc,
        DeviceId = o.DeviceId,
        Type = o.Type,
        CreatedAtUtc = o.CreatedAtUtc,
    };
}
