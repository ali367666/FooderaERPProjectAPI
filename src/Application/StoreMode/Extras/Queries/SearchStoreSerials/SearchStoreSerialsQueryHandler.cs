using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Extras.Queries.SearchStoreSerials;

public class SearchStoreSerialsQueryHandler : StoreExtrasHandlerBase, IRequestHandler<SearchStoreSerialsQuery, List<StoreSerialUnitResponse>>
{
    public SearchStoreSerialsQueryHandler(
        IStoreRepository repository, ICurrentUserService currentUser, Application.StoreMode.Pricing.StorePricingService pricing)
        : base(repository, currentUser, pricing)
    {
    }

    public async Task<List<StoreSerialUnitResponse>> Handle(SearchStoreSerialsQuery query, CancellationToken ct)
    {
        var rows = await _repository.SearchSerialUnitsAsync(
            _currentUser.CompanyId, query.Term, query.ProductId, query.WarehouseId, query.Status, 200, ct);
        return rows.Select(u => MapSerial(u, false)).ToList();
    }
}
