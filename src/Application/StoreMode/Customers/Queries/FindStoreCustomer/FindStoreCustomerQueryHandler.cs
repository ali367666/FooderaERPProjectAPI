using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Customers.Queries.FindStoreCustomer;

public class FindStoreCustomerQueryHandler : StoreCustomersHandlerBase, IRequestHandler<FindStoreCustomerQuery, StoreCustomerResponse>
{
    public FindStoreCustomerQueryHandler(
        IStoreCustomerRepository customers, IStoreTradeRepository trade, IStoreRepository store, ICurrentUserService currentUser, StoreBonusExpiryService bonusExpiry)
        : base(customers, trade, store, currentUser, bonusExpiry)
    {
    }

    public async Task<StoreCustomerResponse> Handle(FindStoreCustomerQuery query, CancellationToken ct)
    {
        var customer = await _customers.FindCustomerAsync(_currentUser.CompanyId, query.Term ?? string.Empty, ct)
            ?? throw new NotFoundException("Bu kod və ya telefonla müştəri tapılmadı.");
        return await MapOneAsync(customer, ct);
    }
}
