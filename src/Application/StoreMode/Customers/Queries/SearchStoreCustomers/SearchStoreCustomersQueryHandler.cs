using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Customers.Queries.SearchStoreCustomers;

public class SearchStoreCustomersQueryHandler : StoreCustomersHandlerBase, IRequestHandler<SearchStoreCustomersQuery, List<StoreCustomerResponse>>
{
    public SearchStoreCustomersQueryHandler(
        IStoreCustomerRepository customers, IStoreTradeRepository trade, IStoreRepository store, ICurrentUserService currentUser, StoreBonusExpiryService bonusExpiry)
        : base(customers, trade, store, currentUser, bonusExpiry)
    {
    }

    public async Task<List<StoreCustomerResponse>> Handle(SearchStoreCustomersQuery query, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var rows = await _customers.SearchCustomersAsync(companyId, query.Term, query.IncludeInactive, 100, ct, query.NewestFirst);
        var debts = await _trade.GetLedgerBalancesAsync(companyId, StoreLedgerPartyType.Customer, ct);
        var bonuses = await _customers.GetBonusBalancesAsync(companyId, ct);
        var shown = (await _store.GetOrCreateSettingsAsync(companyId, ct)).BonusEarnPercent;
        return rows.Select(c => Map(c, debts.GetValueOrDefault(c.Id), bonuses.GetValueOrDefault(c.Id), shown)).ToList();
    }
}
