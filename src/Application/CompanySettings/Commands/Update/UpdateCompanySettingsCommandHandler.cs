using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Responce;
using Application.CompanySettings.Dtos;
using AutoMapper;
using MediatR;

namespace Application.CompanySettings.Commands.Update;

public class UpdateCompanySettingsCommandHandler
    : IRequestHandler<UpdateCompanySettingsCommand, BaseResponse<CompanySettingsResponse>>
{
    private readonly ICompanySettingsRepository _repository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IMapper _mapper;

    public UpdateCompanySettingsCommandHandler(
        ICompanySettingsRepository repository,
        ICurrentUserService currentUserService,
        IMapper mapper)
    {
        _repository = repository;
        _currentUserService = currentUserService;
        _mapper = mapper;
    }

    public async Task<BaseResponse<CompanySettingsResponse>> Handle(
        UpdateCompanySettingsCommand request,
        CancellationToken cancellationToken)
    {
        // SuperAdmin may update any company's settings; a tenant Admin is always confined to their
        // own company regardless of what was requested.
        var companyId = _currentUserService.IsSuperAdmin && request.CompanyId is > 0
            ? request.CompanyId.Value
            : _currentUserService.CompanyId;
        var dto = request.Request;

        var settings = await _repository.GetByCompanyIdAsync(companyId, cancellationToken);

        if (settings is null)
        {
            settings = new Domain.Entities.CompanySettings { CompanyId = companyId };
            await _repository.AddAsync(settings, cancellationToken);
        }

        settings.OpeningTime = dto.OpeningTime;

        // The modules are what the company has bought: the platform sets them (SetCompanyModules); a company's own admin cannot
        // switch one on by sending it with the rest of the settings.
        if (_currentUserService.IsSuperAdmin)
        {
            settings.ModuleFilial = dto.ModuleFilial;
            settings.ModuleAnbar = dto.ModuleAnbar;
            settings.ModuleRezervasyon = dto.ModuleRezervasyon;
            settings.ModuleMasaBolge = dto.ModuleMasaBolge;
            settings.ModulePaket = dto.ModulePaket;
            settings.ModuleOtel = dto.ModuleOtel;
            settings.ModuleFitnes = dto.ModuleFitnes;
            settings.ModuleDataSecimi = dto.ModuleDataSecimi;
            settings.ModuleQiymetSor = dto.ModuleQiymetSor;
        }

        settings.IntegrationWolt = dto.IntegrationWolt;
        settings.IntegrationBolt = dto.IntegrationBolt;
        settings.Integration189Delivery = dto.Integration189Delivery;

        settings.AlertMilliseconds = dto.AlertMilliseconds;
        settings.AlertRingCount = dto.AlertRingCount;
        settings.AlertRingIntervalSeconds = dto.AlertRingIntervalSeconds;
        settings.TableTimeWarningMinutes = dto.TableTimeWarningMinutes;

        settings.LoginLogoUrl = dto.LoginLogoUrl?.Trim();
        settings.ReportLogoUrl = dto.ReportLogoUrl?.Trim();
        settings.WallpaperUrl = dto.WallpaperUrl?.Trim();
        settings.LoginLocation = dto.LoginLocation?.Trim();
        settings.TransparencyLevel = dto.TransparencyLevel;
        settings.ProductColor = dto.ProductColor?.Trim();
        settings.FloorLabel = dto.FloorLabel?.Trim();
        // Kept within what stays readable on the sign-in screen.
        settings.LogoSize = dto.LogoSize is { } logo ? Math.Clamp(logo, 40, 600) : null;
        settings.LoginNameFontSize = dto.LoginNameFontSize is { } font ? Math.Clamp(font, 10, 72) : null;
        settings.LoginNameOpacity = dto.LoginNameOpacity is { } opacity ? Math.Clamp(opacity, 10, 100) : null;
        settings.LoginDisplayName = string.IsNullOrWhiteSpace(dto.LoginDisplayName) ? null : dto.LoginDisplayName.Trim();
        settings.LoginNameColor = HexColorOrNull(dto.LoginNameColor);
        settings.LoginPanelColor = HexColorOrNull(dto.LoginPanelColor);
        settings.LoginPanelImageUrl = string.IsNullOrWhiteSpace(dto.LoginPanelImageUrl) ? null : dto.LoginPanelImageUrl.Trim();
        settings.Slogan = dto.Slogan?.Trim();
        settings.SocialLinks = dto.SocialLinks?.Trim();
        settings.ContactPhoneNumber = dto.ContactPhoneNumber?.Trim();
        settings.ReceiptFontSize = dto.ReceiptFontSize;
        settings.CategoryFontSize = dto.CategoryFontSize;
        settings.ReceiptRestaurantNameFontSize = dto.ReceiptRestaurantNameFontSize;
        settings.AllowReceiptEditAfterPrint = dto.AllowReceiptEditAfterPrint;
        settings.WaiterCanPrintCustomerReceipt = dto.WaiterCanPrintCustomerReceipt;

        settings.PrintAutoOnPayment = dto.PrintAutoOnPayment;
        settings.PrintKitchenOnPayment = dto.PrintKitchenOnPayment;
        settings.PrintShowPreview = dto.PrintShowPreview;
        settings.PrintGroupQuantities = dto.PrintGroupQuantities;
        settings.PrintKitchenGroupQuantities = dto.PrintKitchenGroupQuantities;
        settings.ReceiptShowTime = dto.ReceiptShowTime;
        settings.ReceiptShowWaiterName = dto.ReceiptShowWaiterName;
        settings.ReceiptShowTableName = dto.ReceiptShowTableName;
        settings.ReceiptShowOrderNumber = dto.ReceiptShowOrderNumber;
        settings.ReceiptShowPaymentMethod = dto.ReceiptShowPaymentMethod;
        settings.PrintAskBeforeAutoPrint = dto.PrintAskBeforeAutoPrint;
        settings.ReceiptSimpleMode = dto.ReceiptSimpleMode;
        settings.ReceiptSimpleShowOrderNumber = dto.ReceiptSimpleShowOrderNumber;
        settings.ReceiptSimpleShowWaiterName = dto.ReceiptSimpleShowWaiterName;
        settings.ReceiptSimpleShowTime = dto.ReceiptSimpleShowTime;
        settings.ReceiptSimpleShowPaymentMethod = dto.ReceiptSimpleShowPaymentMethod;
        settings.ReceiptSimpleShowVat = dto.ReceiptSimpleShowVat;
        settings.ReceiptSimpleShowFooter = dto.ReceiptSimpleShowFooter;
        settings.PrintKitchenShowBusinessName = dto.PrintKitchenShowBusinessName;
        settings.KitchenShowWaiterName = dto.KitchenShowWaiterName;
        settings.KitchenShowOrderNumber = dto.KitchenShowOrderNumber;
        settings.KitchenShowTime = dto.KitchenShowTime;
        settings.KitchenShowGuestCount = dto.KitchenShowGuestCount;
        settings.KitchenHeaderText = string.IsNullOrWhiteSpace(dto.KitchenHeaderText) ? null : dto.KitchenHeaderText.Trim();
        settings.KitchenFooterText = string.IsNullOrWhiteSpace(dto.KitchenFooterText) ? null : dto.KitchenFooterText.Trim();
        settings.ReceiptShowBusinessName = dto.ReceiptShowBusinessName;
        settings.PrintKitchenOnHold = dto.PrintKitchenOnHold;
        settings.PrintTransferDocAuto = dto.PrintTransferDocAuto;
        settings.PrintTransferDocDouble = dto.PrintTransferDocDouble;
        settings.PrintChiefCopy = dto.PrintChiefCopy;
        settings.PosMarsEnabled = dto.PosMarsEnabled;
        settings.RequireProductCode = dto.RequireProductCode;
        settings.PaymentCashEnabled = dto.PaymentCashEnabled;
        settings.PaymentCardEnabled = dto.PaymentCardEnabled;
        settings.PaymentCreditEnabled = dto.PaymentCreditEnabled;
        settings.WaiterConfirmWithPin = dto.WaiterConfirmWithPin;
        settings.WaiterCanCancel = dto.WaiterCanCancel;
        settings.LockOrderAfterBill = dto.LockOrderAfterBill;
        settings.PrintKitchenSeparateTickets = dto.PrintKitchenSeparateTickets;
        settings.PosShowChangePanel = dto.PosShowChangePanel;
        settings.PosShowWeighWindow = dto.PosShowWeighWindow;
        settings.PosShowCustomerSelect = dto.PosShowCustomerSelect;
        settings.PosShowHoldButton = dto.PosShowHoldButton;
        settings.PosShowClock = dto.PosShowClock;
        settings.TableShowWaiter = dto.TableShowWaiter;
        settings.TableShowNote = dto.TableShowNote;
        settings.TableShowTime = dto.TableShowTime;
        settings.TableShowAmount = dto.TableShowAmount;
        settings.TableBusyWarning = dto.TableBusyWarning;
        settings.TableReservationWarning = dto.TableReservationWarning;
        settings.TablePricesFromStation = dto.TablePricesFromStation;
        settings.PriceFromWarehouseSale = dto.PriceFromWarehouseSale;
        settings.TouchScreenMode = dto.TouchScreenMode;
        settings.ThemePrimaryColor = string.IsNullOrWhiteSpace(dto.ThemePrimaryColor) ? null : dto.ThemePrimaryColor.Trim();
        settings.ThemeRadius = dto.ThemeRadius is "square" or "medium" or "round" ? dto.ThemeRadius : null;
        settings.ReceiptPaperWidth = dto.ReceiptPaperWidth == 58 ? 58 : 80;
        settings.ReceiptHeaderText = string.IsNullOrWhiteSpace(dto.ReceiptHeaderText) ? null : dto.ReceiptHeaderText.Trim();
        settings.ReceiptFooterText = string.IsNullOrWhiteSpace(dto.ReceiptFooterText) ? null : dto.ReceiptFooterText.Trim();
        settings.ReceiptSortMode = dto.ReceiptSortMode is "name" or "category" ? dto.ReceiptSortMode : "order";
        settings.ReceiptShowLogo = dto.ReceiptShowLogo;
        settings.ReceiptLogoWidth = Math.Clamp(dto.ReceiptLogoWidth, 20, 100);
        settings.ReceiptSocialPosition = dto.ReceiptSocialPosition == "bottom" ? "bottom" : "top";
        settings.ReceiptGiftNote = string.IsNullOrWhiteSpace(dto.ReceiptGiftNote) ? null : dto.ReceiptGiftNote.Trim();
        settings.ReceiptGiftNoteFontSize = Math.Clamp(dto.ReceiptGiftNoteFontSize, 12, 40);
        settings.AskGuestCountOnOpen = dto.AskGuestCountOnOpen;
        settings.SingleWaiterMode = dto.SingleWaiterMode;
        settings.DefaultVatPercent = dto.DefaultVatPercent;
        settings.ServiceChargePercent = dto.ServiceChargePercent is > 0 and var service ? Math.Round(service, 2, MidpointRounding.AwayFromZero) : null;

        await _repository.SaveChangesAsync(cancellationToken);

        var response = _mapper.Map<CompanySettingsResponse>(settings);
        return BaseResponse<CompanySettingsResponse>.Ok(response, "Tənzimləmələr saxlanıldı.");
    }

    /// <summary>The colour goes into a page's style, so only a plain "#rrggbb" is kept.</summary>
    private static string? HexColorOrNull(string? value) =>
        value?.Trim() is { Length: 7 } hex && hex[0] == '#' && hex.Skip(1).All(Uri.IsHexDigit) ? hex.ToLowerInvariant() : null;
}
