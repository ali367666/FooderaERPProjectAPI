using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Extras.Queries.GetStoreHeldSales;

public class GetStoreHeldSalesQueryHandler : StoreExtrasHandlerBase, IRequestHandler<GetStoreHeldSalesQuery, List<StoreHeldSaleResponse>>
{
    public GetStoreHeldSalesQueryHandler(
        IStoreRepository repository, ICurrentUserService currentUser, Application.StoreMode.Pricing.StorePricingService pricing)
        : base(repository, currentUser, pricing)
    {
    }

    public async Task<List<StoreHeldSaleResponse>> Handle(GetStoreHeldSalesQuery query, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        _ = await _repository.GetRegisterAsync(query.RegisterId, companyId, ct)
            ?? throw new NotFoundException("Kassa tapılmadı.");

        var rows = await _repository.GetHeldSalesAsync(companyId, query.RegisterId, ct);
        var names = await _repository.GetUserNamesAsync(rows.Select(r => r.CashierUserId), ct);
        return rows.Select(r => MapHeld(r, names)).ToList();
    }
}
