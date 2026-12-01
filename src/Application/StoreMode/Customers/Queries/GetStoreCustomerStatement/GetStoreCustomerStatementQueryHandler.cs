using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Customers.Queries.GetStoreCustomerStatement;

public class GetStoreCustomerStatementQueryHandler : StoreCustomersHandlerBase, IRequestHandler<GetStoreCustomerStatementQuery, StoreCustomerStatementResponse>
{
    public GetStoreCustomerStatementQueryHandler(
        IStoreCustomerRepository customers, IStoreTradeRepository trade, IStoreRepository store, ICurrentUserService currentUser, StoreBonusExpiryService bonusExpiry)
        : base(customers, trade, store, currentUser, bonusExpiry)
    {
    }

    public Task<StoreCustomerStatementResponse> Handle(GetStoreCustomerStatementQuery query, CancellationToken ct)
        => StatementAsync(query, ct);
}
