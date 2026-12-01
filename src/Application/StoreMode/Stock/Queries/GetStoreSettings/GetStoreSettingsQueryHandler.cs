using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Stock.Queries.GetStoreSettings;

public class GetStoreSettingsQueryHandler : StoreStockHandlerBase, IRequestHandler<GetStoreSettingsQuery, StoreSettingsResponse>
{
    private readonly IStoreRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetStoreSettingsQueryHandler(IStoreRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public async Task<StoreSettingsResponse> Handle(GetStoreSettingsQuery query, CancellationToken ct)
    {
        var settings = await _repository.GetOrCreateSettingsAsync(_currentUser.CompanyId, ct);
        await _repository.SaveChangesAsync(ct);
        return new StoreSettingsResponse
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
        };
    }
}
