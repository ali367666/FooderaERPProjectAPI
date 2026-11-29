using Application.StoreMode.Sync.Dtos.Response;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Sync.Queries.GetStoreSyncOperations;

public record GetStoreSyncOperationsQuery(StoreSyncStatus? Status, string? DeviceId) : IRequest<List<StoreSyncOperationResult>>;
