using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Trade.Queries.GetStorePriceHistory;

public class GetStorePriceHistoryQueryHandler : StoreSuppliersHandlerBase, IRequestHandler<GetStorePriceHistoryQuery, List<StorePriceHistoryResponse>>
{
    private readonly IStoreTradeRepository _trade;
    private readonly IStoreRepository _store;
    private readonly ICurrentUserService _currentUser;

    public GetStorePriceHistoryQueryHandler(
        IStoreTradeRepository trade, IStoreRepository store, ICurrentUserService currentUser)
    {
        _trade = trade;
        _store = store;
        _currentUser = currentUser;
    }

    public async Task<List<StorePriceHistoryResponse>> Handle(GetStorePriceHistoryQuery query, CancellationToken ct)
    {
        var rows = await _trade.GetPriceHistoryAsync(_currentUser.CompanyId, query.ProductId, ct);
        var names = await _store.GetUserNamesAsync(rows.Select(r => r.CreatedByUserId).OfType<int>(), ct);
        return rows.Select(r => new StorePriceHistoryResponse
        {
            PriceType = r.PriceType,
            PriceTypeName = r.PriceType.ToString(),
            OldPrice = r.OldPrice,
            NewPrice = r.NewPrice,
            EffectiveFromUtc = r.EffectiveFromUtc,
            ChangedByName = r.CreatedByUserId is { } id && names.TryGetValue(id, out var n) ? n : null,
            Reason = r.Reason,
        }).ToList();
    }
}
