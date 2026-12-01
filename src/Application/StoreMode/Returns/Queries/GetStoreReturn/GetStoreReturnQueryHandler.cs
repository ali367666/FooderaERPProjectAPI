using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Returns.Queries.GetStoreReturn;

public class GetStoreReturnQueryHandler : IRequestHandler<GetStoreReturnQuery, StoreReturnResponse>
{
    private readonly IStoreRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly StoreReturnProcessor _returns;

    public GetStoreReturnQueryHandler(
        IStoreRepository repository, ICurrentUserService currentUser, StoreReturnProcessor returns)
    {
        _repository = repository;
        _currentUser = currentUser;
        _returns = returns;
    }

    public async Task<StoreReturnResponse> Handle(GetStoreReturnQuery query, CancellationToken ct)
    {
        var ret = await _repository.GetReturnAsync(query.Id, _currentUser.CompanyId, ct)
            ?? throw new NotFoundException("Qaytarma tapılmadı.");
        return await _returns.MapAsync(ret, ct);
    }
}
