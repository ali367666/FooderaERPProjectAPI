using Application.StoreMode.Sync.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Sync.Queries.GetStoreSyncOperations;

public class GetStoreSyncOperationsQueryHandler : StoreSyncHandlerBase, IRequestHandler<GetStoreSyncOperationsQuery, List<StoreSyncOperationResult>>
{
    private readonly IStoreSyncRepository _sync;
    private readonly ICurrentUserService _currentUser;

    public GetStoreSyncOperationsQueryHandler(IStoreSyncRepository sync, ICurrentUserService currentUser)
    {
        _sync = sync;
        _currentUser = currentUser;
    }

    public async Task<List<StoreSyncOperationResult>> Handle(GetStoreSyncOperationsQuery query, CancellationToken ct)
        => (await _sync.SearchAsync(_currentUser.CompanyId, query.Status, string.IsNullOrWhiteSpace(query.DeviceId) ? null : query.DeviceId, 200, ct))
            .Select(Map).ToList();
}
