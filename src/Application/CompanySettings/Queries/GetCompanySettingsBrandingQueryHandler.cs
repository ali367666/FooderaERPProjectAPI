using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Responce;
using Application.CompanySettings.Dtos;
using Application.License;
using MediatR;

namespace Application.CompanySettings.Queries;

public class GetCompanySettingsBrandingQueryHandler
    : IRequestHandler<GetCompanySettingsBrandingQuery, BaseResponse<CompanySettingsBrandingResponse>>
{
    private readonly ICompanySettingsRepository _repository;
    private readonly IRestaurantSettingsRepository _restaurantSettingsRepository;
    private readonly ILicenseRepository _licenseRepository;
    private readonly IPlatformContactRepository _platformContactRepository;

    public GetCompanySettingsBrandingQueryHandler(
        ICompanySettingsRepository repository,
        IRestaurantSettingsRepository restaurantSettingsRepository,
        ILicenseRepository licenseRepository,
        IPlatformContactRepository platformContactRepository)
    {
        _repository = repository;
        _restaurantSettingsRepository = restaurantSettingsRepository;
        _licenseRepository = licenseRepository;
        _platformContactRepository = platformContactRepository;
    }

    public async Task<BaseResponse<CompanySettingsBrandingResponse>> Handle(
        GetCompanySettingsBrandingQuery request,
        CancellationToken cancellationToken)
    {
        var settings = await _repository.GetByCompanyIdAsync(request.CompanyId, cancellationToken);

        // Company has never opened the settings page yet — default every module to ON so
        // nothing disappears from the sidebar/POS until someone explicitly turns it off.
        var response = settings is null
            ? new CompanySettingsBrandingResponse
            {
                ModuleFilial = true,
                ModuleAnbar = true,
                ModuleRezervasyon = true,
                ModuleMasaBolge = true
            }
            : new CompanySettingsBrandingResponse
            {
                OpeningTime = settings.OpeningTime,
                WorksWithShifts = settings.OpeningTime is null,
                LoginLogoUrl = settings.LoginLogoUrl,
                ReportLogoUrl = settings.ReportLogoUrl,
                WallpaperUrl = settings.WallpaperUrl,
                LoginLocation = settings.LoginLocation,
                TransparencyLevel = settings.TransparencyLevel,
                FloorLabel = settings.FloorLabel,
                LogoSize = settings.LogoSize,
                LoginNameFontSize = settings.LoginNameFontSize,
                LoginNameOpacity = settings.LoginNameOpacity,
                LoginDisplayName = settings.LoginDisplayName,
                LoginNameColor = settings.LoginNameColor,
                LoginPanelColor = settings.LoginPanelColor,
                LoginPanelImageUrl = settings.LoginPanelImageUrl,
                SocialLinks = settings.SocialLinks,
                Slogan = settings.Slogan,
                ProductColor = settings.ProductColor,
                ContactPhoneNumber = settings.ContactPhoneNumber,
                ReceiptFontSize = settings.ReceiptFontSize,
                CategoryFontSize = settings.CategoryFontSize,
                ReceiptRestaurantNameFontSize = settings.ReceiptRestaurantNameFontSize,
                AllowReceiptEditAfterPrint = settings.AllowReceiptEditAfterPrint,
                WaiterCanPrintCustomerReceipt = settings.WaiterCanPrintCustomerReceipt,
                AlertMilliseconds = settings.AlertMilliseconds,
                AlertRingCount = settings.AlertRingCount,
                AlertRingIntervalSeconds = settings.AlertRingIntervalSeconds,
                TableTimeWarningMinutes = settings.TableTimeWarningMinutes,
                ModuleFilial = settings.ModuleFilial,
                ModuleAnbar = settings.ModuleAnbar,
                ModuleRezervasyon = settings.ModuleRezervasyon,
                ModuleMasaBolge = settings.ModuleMasaBolge,
                ModulePaket = settings.ModulePaket,
                ModuleOtel = settings.ModuleOtel,
                ModuleFitnes = settings.ModuleFitnes,
                ModuleDataSecimi = settings.ModuleDataSecimi,
                ModuleQiymetSor = settings.ModuleQiymetSor,
                ModuleKompleks = settings.ModuleKompleks,
                ModuleDepartment = settings.ModuleDepartment,
                SalesEditLocked = settings.SalesEditLocked,
                StoreCorrectionsAllowed = settings.StoreCorrectionsAllowed,
                KitchenApprovalRequired = settings.KitchenApprovalRequired,
                StoreCostMethod = (int)settings.StoreCostMethod,
                PrintAutoOnPayment = settings.PrintAutoOnPayment,
                PrintKitchenOnPayment = settings.PrintKitchenOnPayment,
                PrintShowPreview = settings.PrintShowPreview,
                PrintGroupQuantities = settings.PrintGroupQuantities,
                PrintKitchenGroupQuantities = settings.PrintKitchenGroupQuantities,
                ReceiptShowTime = settings.ReceiptShowTime,
                ReceiptShowWaiterName = settings.ReceiptShowWaiterName,
                ReceiptShowTableName = settings.ReceiptShowTableName,
                ReceiptShowOrderNumber = settings.ReceiptShowOrderNumber,
                ReceiptShowPaymentMethod = settings.ReceiptShowPaymentMethod,
                PrintAskBeforeAutoPrint = settings.PrintAskBeforeAutoPrint,
                ReceiptSimpleMode = settings.ReceiptSimpleMode,
                ReceiptSimpleShowOrderNumber = settings.ReceiptSimpleShowOrderNumber,
                ReceiptSimpleShowWaiterName = settings.ReceiptSimpleShowWaiterName,
                ReceiptSimpleShowTime = settings.ReceiptSimpleShowTime,
                ReceiptSimpleShowPaymentMethod = settings.ReceiptSimpleShowPaymentMethod,
                ReceiptSimpleShowVat = settings.ReceiptSimpleShowVat,
                ReceiptSimpleShowFooter = settings.ReceiptSimpleShowFooter,
                PrintKitchenShowBusinessName = settings.PrintKitchenShowBusinessName,
                ReceiptShowBusinessName = settings.ReceiptShowBusinessName,
                PrintKitchenOnHold = settings.PrintKitchenOnHold,
                PrintTransferDocAuto = settings.PrintTransferDocAuto,
                PrintTransferDocDouble = settings.PrintTransferDocDouble,
                PrintChiefCopy = settings.PrintChiefCopy,
                PosMarsEnabled = settings.PosMarsEnabled,
                RequireProductCode = settings.RequireProductCode,
                PaymentCashEnabled = settings.PaymentCashEnabled,
                PaymentCardEnabled = settings.PaymentCardEnabled,
                PaymentCreditEnabled = settings.PaymentCreditEnabled,
                WaiterConfirmWithPin = settings.WaiterConfirmWithPin,
                WaiterCanCancel = settings.WaiterCanCancel,
                LockOrderAfterBill = settings.LockOrderAfterBill,
                PrintKitchenSeparateTickets = settings.PrintKitchenSeparateTickets,
                PosShowChangePanel = settings.PosShowChangePanel,
                PosShowWeighWindow = settings.PosShowWeighWindow,
                PosShowCustomerSelect = settings.PosShowCustomerSelect,
                PosShowHoldButton = settings.PosShowHoldButton,
                PosShowClock = settings.PosShowClock,
                TableShowWaiter = settings.TableShowWaiter,
                TableShowNote = settings.TableShowNote,
                TableShowTime = settings.TableShowTime,
                TableShowAmount = settings.TableShowAmount,
                TableBusyWarning = settings.TableBusyWarning,
                TableReservationWarning = settings.TableReservationWarning,
                TablePricesFromStation = settings.TablePricesFromStation,
                PriceFromWarehouseSale = settings.PriceFromWarehouseSale,
                ThemePrimaryColor = settings.ThemePrimaryColor,
                ThemeRadius = settings.ThemeRadius,
                ReceiptPaperWidth = settings.ReceiptPaperWidth,
                ReceiptHeaderText = settings.ReceiptHeaderText,
                ReceiptFooterText = settings.ReceiptFooterText,
                ReceiptSortMode = settings.ReceiptSortMode,
                ReceiptShowLogo = settings.ReceiptShowLogo,
                ReceiptLogoWidth = settings.ReceiptLogoWidth,
                ReceiptSocialPosition = settings.ReceiptSocialPosition,
                ReceiptGiftNote = settings.ReceiptGiftNote,
                ReceiptGiftNoteFontSize = settings.ReceiptGiftNoteFontSize,
                TouchScreenMode = settings.TouchScreenMode,
                AskGuestCountOnOpen = settings.AskGuestCountOnOpen,
                SingleWaiterMode = settings.SingleWaiterMode,
                DefaultVatPercent = settings.DefaultVatPercent
            };

        // İstirahət Kompleksi rejimində, hər Filialın öz modul dəsti Company-nin ümumisinin üzərinə
        // yazılır (ModuleFilial istisna — o, Company səviyyəsində qalır).
        if (response.ModuleKompleks && request.RestaurantId is > 0)
        {
            var branchSettings = await _restaurantSettingsRepository.GetByRestaurantIdAsync(
                request.RestaurantId.Value, cancellationToken);

            if (branchSettings is not null)
            {
                response.ModuleAnbar = branchSettings.ModuleAnbar;
                response.ModuleRezervasyon = branchSettings.ModuleRezervasyon;
                response.ModuleMasaBolge = branchSettings.ModuleMasaBolge;
                response.ModulePaket = branchSettings.ModulePaket;
                response.ModuleOtel = branchSettings.ModuleOtel;
                response.ModuleFitnes = branchSettings.ModuleFitnes;
                response.ModuleDataSecimi = branchSettings.ModuleDataSecimi;
                response.ModuleQiymetSor = branchSettings.ModuleQiymetSor;
            }
        }

        // The POS login screen has no signed-in user, so it reads the licence countdown from here.
        var license = await _licenseRepository.GetByCompanyIdAsync(request.CompanyId, cancellationToken);
        var licenseStatus = new LicenseStatusResponse();
        LicenseMapping.Fill(licenseStatus, license, request.CompanyId, DateTime.UtcNow);
        response.LicenseDaysLeft = licenseStatus.DaysLeft;

        // ...and our phone and working hours, the ones the admin panel's "contact us" window shows.
        var contact = await _platformContactRepository.GetAsync(cancellationToken);
        response.ServicePhone = string.IsNullOrWhiteSpace(contact?.Phone) ? null : contact.Phone.Trim();
        response.ServiceWorkHours = string.IsNullOrWhiteSpace(contact?.WorkHours) ? null : contact.WorkHours.Trim();

        return BaseResponse<CompanySettingsBrandingResponse>.Ok(response);
    }
}
