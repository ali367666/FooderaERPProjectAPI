using Microsoft.Extensions.DependencyInjection;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Notifications;
using Application.StoreMode.Sync.Commands.PushStoreSync;
using Application.StoreMode.Sync.Dtos.Response;
using Application.StoreMode.Sync.Queries.GetStoreSyncOperations;
using Application.StoreMode.Sync.Queries.PullStoreSync;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Tests;

/// <summary>Sends each request to its own handler, so one object can drive the whole feature in a test.</summary>
public class StoreSyncHandlers
{
    private readonly PushStoreSyncCommandHandler _pushStoreSyncCommand;
    private readonly GetStoreSyncOperationsQueryHandler _getStoreSyncOperationsQuery;
    private readonly PullStoreSyncQueryHandler _pullStoreSyncQuery;

    public StoreSyncHandlers(
        IStoreSyncRepository sync, IStoreRepository store, ICurrentUserService currentUser, IServiceScopeFactory scopes, StoreNotifier notifier, ILogger<StoreSyncHandlers> logger, Application.StoreMode.Pricing.StorePricingService pricing)
    {
        _pushStoreSyncCommand = new PushStoreSyncCommandHandler(sync, currentUser, scopes, notifier, NullLogger<PushStoreSyncCommandHandler>.Instance);
        _getStoreSyncOperationsQuery = new GetStoreSyncOperationsQueryHandler(sync, currentUser);
        _pullStoreSyncQuery = new PullStoreSyncQueryHandler(store, currentUser, pricing);
    }

    public Task<List<StoreSyncOperationResult>> Handle(PushStoreSyncCommand request, CancellationToken ct = default)
        => _pushStoreSyncCommand.Handle(request, ct);

    public Task<List<StoreSyncOperationResult>> Handle(GetStoreSyncOperationsQuery request, CancellationToken ct = default)
        => _getStoreSyncOperationsQuery.Handle(request, ct);

    public Task<StoreSyncPullResponse> Handle(PullStoreSyncQuery request, CancellationToken ct = default)
        => _pullStoreSyncQuery.Handle(request, ct);
}
