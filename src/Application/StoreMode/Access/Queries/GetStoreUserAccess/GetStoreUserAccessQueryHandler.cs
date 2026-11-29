using Application.StoreMode.Access.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Access.Queries.GetStoreUserAccess;

public class GetStoreUserAccessQueryHandler : IRequestHandler<GetStoreUserAccessQuery, StoreUserAccessResponse>
{
    private readonly IStoreAccessRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetStoreUserAccessQueryHandler(IStoreAccessRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public async Task<StoreUserAccessResponse> Handle(GetStoreUserAccessQuery query, CancellationToken ct)
        => new() { UserId = query.UserId, BranchIds = await _repository.GetBranchIdsAsync(_currentUser.CompanyId, query.UserId, ct) };
}
