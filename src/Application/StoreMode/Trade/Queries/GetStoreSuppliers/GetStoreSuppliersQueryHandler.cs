using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Trade.Queries.GetStoreSuppliers;

public class GetStoreSuppliersQueryHandler : StoreSuppliersHandlerBase, IRequestHandler<GetStoreSuppliersQuery, List<StoreSupplierResponse>>
{
    private readonly IStoreTradeRepository _trade;
    private readonly ICurrentUserService _currentUser;

    public GetStoreSuppliersQueryHandler(IStoreTradeRepository trade, ICurrentUserService currentUser)
    {
        _trade = trade;
        _currentUser = currentUser;
    }

    public async Task<List<StoreSupplierResponse>> Handle(GetStoreSuppliersQuery query, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var suppliers = await _trade.GetSuppliersAsync(companyId, query.IncludeInactive, ct);
        var balances = await _trade.GetLedgerBalancesAsync(companyId, StoreLedgerPartyType.Supplier, ct);
        return suppliers.Select(s => Map(s, balances.GetValueOrDefault(s.Id))).ToList();
    }
}
