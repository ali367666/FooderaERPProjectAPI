using Application.StoreMode.Sync.Dtos.Request;
using Application.StoreMode.Sync.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Sync.Commands.PushStoreSync;

/// <summary>What a till device sends when it is back online: its waiting operations, each handled once and answered separately.</summary>
public record PushStoreSyncCommand(StoreSyncPushRequest Request) : IRequest<List<StoreSyncOperationResult>>;
