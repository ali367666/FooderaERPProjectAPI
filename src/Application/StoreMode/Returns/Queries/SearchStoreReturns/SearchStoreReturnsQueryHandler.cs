using Application.StoreMode.Access;
using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using MediatR;

namespace Application.StoreMode.Returns.Queries.SearchStoreReturns;

public class SearchStoreReturnsQueryHandler : IRequestHandler<SearchStoreReturnsQuery, List<StoreReturnResponse>>
{
    private readonly IStoreRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly StoreReturnProcessor _returns;
    private readonly StoreAccessService _access;

    public SearchStoreReturnsQueryHandler(
        IStoreRepository repository, ICurrentUserService currentUser, StoreReturnProcessor returns, StoreAccessService access)
    {
        _repository = repository;
        _currentUser = currentUser;
        _returns = returns;
        _access = access;
    }

    public async Task<List<StoreReturnResponse>> Handle(SearchStoreReturnsQuery query, CancellationToken ct)
    {
        DateTime? fromUtc = query.From is { } f ? ReportPeriodResolver.StoreFromUtc(f) : null;
        DateTime? toUtc = query.To is { } t ? ReportPeriodResolver.StoreToUtc(t) : null;

        var rows = await _repository.SearchReturnsAsync(_currentUser.CompanyId, fromUtc, toUtc, 200, ct,
            await _access.BranchScopeAsync(query.RestaurantId, ct));
        var result = new List<StoreReturnResponse>();
        foreach (var r in rows)
            result.Add(await _returns.MapAsync(r, ct));
        return result;
    }
}
