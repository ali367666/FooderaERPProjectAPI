using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Stock.Commands.UpdateStoreSettings;

public class UpdateStoreSettingsCommandHandler : StoreStockHandlerBase, IRequestHandler<UpdateStoreSettingsCommand, StoreSettingsResponse>
{
    private readonly IStoreRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public UpdateStoreSettingsCommandHandler(IStoreRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public async Task<StoreSettingsResponse> Handle(UpdateStoreSettingsCommand command, CancellationToken ct)
    {
        var settings = await _repository.GetOrCreateSettingsAsync(_currentUser.CompanyId, ct);
        if (command.Request.MaxDiscountPercent is < 0 or > 100)
            throw new BadRequestException("Endirim limiti 0 ilə 100 arasında olmalıdır.");

        settings.AllowNegativeStock = command.Request.AllowNegativeStock;
        if (command.Request.BonusEarnPercent is < 0 or > 100 || command.Request.BonusMaxPaymentPercent is < 0 or > 100)
            throw new BadRequestException("Bonus faizləri 0 ilə 100 arasında olmalıdır.");

        settings.MaxDiscountPercent = command.Request.MaxDiscountPercent;
        settings.BonusEarnPercent = command.Request.BonusEarnPercent;
        settings.BonusMaxPaymentPercent = command.Request.BonusMaxPaymentPercent;
        if (command.Request.BonusExpiryDays < 0)
            throw new BadRequestException("Bonusun müddəti mənfi ola bilməz.");
        settings.BonusExpiryDays = command.Request.BonusExpiryDays;
        settings.FiscalEnabled = command.Request.FiscalEnabled;
        if (command.Request.ReceiptWidthMm is not (58 or 80))
            throw new BadRequestException("Çek eni 58 və ya 80 mm olmalıdır.");
        settings.ReceiptWidthMm = command.Request.ReceiptWidthMm;
        settings.ReceiptHeader = string.IsNullOrWhiteSpace(command.Request.ReceiptHeader) ? null : command.Request.ReceiptHeader.Trim();
        settings.ReceiptFooter = string.IsNullOrWhiteSpace(command.Request.ReceiptFooter) ? null : command.Request.ReceiptFooter.Trim();
        settings.AllowReceiptlessSale = command.Request.AllowReceiptlessSale;
        if (command.Request.QuickSlotCount is < 1 or > 10000)
            throw new BadRequestException("Sürətli düymələrin sayı 1 ilə 10000 arasında olmalıdır.");
        settings.QuickSlotCount = command.Request.QuickSlotCount;
        if (command.Request.QuickSlotPageSize is < 1 or > 500)
            throw new BadRequestException("Bir səhifədəki düymə sayı 1 ilə 500 arasında olmalıdır.");
        settings.QuickSlotPageSize = command.Request.QuickSlotPageSize;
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
