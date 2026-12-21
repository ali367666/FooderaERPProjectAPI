using Application.Sync.Dtos.Response;
using MediatR;

namespace Application.Sync.Queries.GetSyncStatus;

public record GetSyncStatusQuery : IRequest<SyncStatusResponse>;
