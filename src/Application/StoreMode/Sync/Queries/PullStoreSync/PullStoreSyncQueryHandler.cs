using Application.StoreMode.Catalog.Dtos;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Sync.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Sync.Queries.PullStoreSync;

public class PullStoreSyncQueryHandler : StoreSyncHandlerBase, IRequestHandler<PullStoreSyncQuery, StoreSyncPullResponse>
{
    private readonly IStoreRepository _store;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Pricing.StorePricingService _pricing;
    private const int MaxProducts = 20_000;

    public PullStoreSyncQueryHandler(
        IStoreRepository store, ICurrentUserService currentUser, Application.StoreMode.Pricing.StorePricingService pricing)
    {
        _store = store;
        _currentUser = currentUser;
        _pricing = pricing;
    }

    public async Task<StoreSyncPullResponse> Handle(PullStoreSyncQuery query, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var settings = await _store.GetOrCreateSettingsAsync(companyId, ct);
        var response = new StoreSyncPullResponse
        {
            ServerTimeUtc = DateTime.UtcNow,
            Settings = new StoreSettingsResponse
            {
                AllowNegativeStock = settings.AllowNegativeStock,
                MaxDiscountPercent = settings.MaxDiscountPercent,
                BonusEarnPercent = settings.BonusEarnPercent,
                BonusMaxPaymentPercent = settings.BonusMaxPaymentPercent,
                BonusExpiryDays = settings.BonusExpiryDays,
                FiscalEnabled = settings.FiscalEnabled,
                ReceiptWidthMm = settings.ReceiptWidthMm,
                ReceiptHeader = settings.ReceiptHeader,
                ReceiptFooter = settings.ReceiptFooter,
                AllowReceiptlessSale = settings.AllowReceiptlessSale,
                QuickSlotCount = settings.QuickSlotCount,
                QuickSlotPageSize = settings.QuickSlotPageSize,
            },
        };

        for (var skip = 0; skip < MaxProducts; skip += 500)
        {
            var (items, _) = await _store.SearchProductsAsync(companyId, null, null, true, skip, 500, ct);
            if (items.Count == 0) break;
            Dictionary<int, decimal>? stock = null;
            if (query.WarehouseId is { } warehouseId)
                stock = await _store.GetWarehouseQuantitiesAsync(companyId, warehouseId, items.Select(i => i.Id).ToList(), ct);
            var batch = items.Select(p => StoreProductMapper.ToResponse(p, stock?.GetValueOrDefault(p.Id))).ToList();
            await _pricing.ApplyAsync(batch, query.WarehouseId, ct);
            response.Products.AddRange(batch);
            if (items.Count < 500) break;
        }

        return response;
    }
}
