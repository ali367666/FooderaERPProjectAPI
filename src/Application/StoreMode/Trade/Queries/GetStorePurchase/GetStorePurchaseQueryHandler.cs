using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Trade.Queries.GetStorePurchase;

public class GetStorePurchaseQueryHandler : StorePurchasesHandlerBase, IRequestHandler<GetStorePurchaseQuery, StorePurchaseResponse>
{
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public GetStorePurchaseQueryHandler(
        IStoreTradeRepository trade, IStoreRepository store, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
        : base(trade, store)
    {
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<StorePurchaseResponse> Handle(GetStorePurchaseQuery query, CancellationToken ct)
    {
        var purchase = await _trade.GetPurchaseAsync(query.Id, _currentUser.CompanyId, ct)
            ?? throw new NotFoundException("Alış tapılmadı.");
        await _access.EnsureWarehouseAsync(purchase.WarehouseId, ct);
        return await MapAsync(purchase, ct);
    }
}
