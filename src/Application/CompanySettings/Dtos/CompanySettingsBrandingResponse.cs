namespace Application.CompanySettings.Dtos;

public class CompanySettingsBrandingResponse
{
    public TimeSpan? OpeningTime { get; set; }

    /// <summary>
    /// True when the company works in shifts (no opening time set): the POS report screen then offers closing the shift.
    /// False when it works by the day (an opening time is set) - there is no shift to close.
    /// </summary>
    public bool WorksWithShifts { get; set; }
    public string? LoginLogoUrl { get; set; }
    public string? ReportLogoUrl { get; set; }
    public string? WallpaperUrl { get; set; }
    public string? LoginLocation { get; set; }
    public int? TransparencyLevel { get; set; }
    public string? FloorLabel { get; set; }
    public int? LogoSize { get; set; }
    /// <summary>The company name under the logo on the POS sign-in screen: font size (px) and how solid it is (%).</summary>
    public int? LoginNameFontSize { get; set; }
    public int? LoginNameOpacity { get; set; }
    /// <summary>The left side of the POS sign-in screen: the name shown in place of the company's, its colour, and the panel's colour and picture.</summary>
    public string? LoginDisplayName { get; set; }
    public string? LoginNameColor { get; set; }
    public string? LoginPanelColor { get; set; }
    public string? LoginPanelImageUrl { get; set; }
    public string? SocialLinks { get; set; }
    public string? Slogan { get; set; }
    public string? ProductColor { get; set; }
    public string? ContactPhoneNumber { get; set; }
    public int? ReceiptFontSize { get; set; }
    public int? CategoryFontSize { get; set; }
    public int? ReceiptRestaurantNameFontSize { get; set; }
    public bool AllowReceiptEditAfterPrint { get; set; } = true;
    public bool WaiterCanPrintCustomerReceipt { get; set; } = true;

    public int? AlertMilliseconds { get; set; }
    public int? AlertRingCount { get; set; }
    public int? AlertRingIntervalSeconds { get; set; }
    public int? TableTimeWarningMinutes { get; set; }


    public bool ModuleFilial { get; set; }
    public bool ModuleAnbar { get; set; }
    public bool ModuleRezervasyon { get; set; }
    public bool ModuleMasaBolge { get; set; }
    public bool ModulePaket { get; set; }
    public bool ModuleOtel { get; set; }
    public bool ModuleFitnes { get; set; }
    public bool ModuleDataSecimi { get; set; }
    public bool ModuleQiymetSor { get; set; }
    public bool ModuleKompleks { get; set; }
    public bool ModuleDepartment { get; set; } = true;
    public bool SalesEditLocked { get; set; }
    public bool StoreCorrectionsAllowed { get; set; }
    public bool KitchenApprovalRequired { get; set; } = true;

    /// <summary>0 = weighted average, 1 = FIFO, 2 = LIFO (set by the SuperAdmin).</summary>
    public int StoreCostMethod { get; set; }

    public bool PrintAutoOnPayment { get; set; }
    public bool PrintKitchenOnPayment { get; set; }
    public bool PrintShowPreview { get; set; } = true;
    public bool PrintGroupQuantities { get; set; } = true;
    public bool PrintKitchenGroupQuantities { get; set; }
    public bool ReceiptShowTime { get; set; } = true;
    public bool ReceiptShowWaiterName { get; set; } = true;
    public bool ReceiptShowTableName { get; set; } = true;
    public bool ReceiptShowOrderNumber { get; set; } = true;
    public bool ReceiptShowPaymentMethod { get; set; } = true;
    public bool PrintAskBeforeAutoPrint { get; set; }
    public bool ReceiptSimpleMode { get; set; }
    public bool ReceiptSimpleShowOrderNumber { get; set; }
    public bool ReceiptSimpleShowWaiterName { get; set; }
    public bool ReceiptSimpleShowTime { get; set; }
    public bool ReceiptSimpleShowPaymentMethod { get; set; }
    public bool ReceiptSimpleShowVat { get; set; }
    public bool ReceiptSimpleShowFooter { get; set; }

    public bool PrintKitchenShowBusinessName { get; set; } = true;
    public bool ReceiptShowBusinessName { get; set; } = true;
    public bool PrintKitchenOnHold { get; set; }
    public bool PrintTransferDocAuto { get; set; }
    public bool PrintTransferDocDouble { get; set; }
    public bool PrintChiefCopy { get; set; }
    public bool PosMarsEnabled { get; set; }
    public bool RequireProductCode { get; set; }
    public bool PaymentCashEnabled { get; set; } = true;
    public bool PaymentCardEnabled { get; set; } = true;
    public bool PaymentCreditEnabled { get; set; } = true;
    public bool WaiterConfirmWithPin { get; set; }
    public bool WaiterCanCancel { get; set; } = true;
    public bool LockOrderAfterBill { get; set; }
    public bool PrintKitchenSeparateTickets { get; set; }
    public bool PosShowChangePanel { get; set; } = true;
    public bool PosShowWeighWindow { get; set; } = true;
    public bool PosShowCustomerSelect { get; set; } = true;
    public bool PosShowHoldButton { get; set; } = true;
    public bool PosShowClock { get; set; } = true;
    public bool TableShowWaiter { get; set; } = true;
    public bool TableShowNote { get; set; } = true;
    public bool TableShowTime { get; set; } = true;
    public bool TableShowAmount { get; set; } = true;
    public bool TableBusyWarning { get; set; } = true;
    public bool TableReservationWarning { get; set; } = true;
    public bool TablePricesFromStation { get; set; } = true;
    public bool PriceFromWarehouseSale { get; set; } = true;
    public string? ThemePrimaryColor { get; set; }
    public string? ThemeRadius { get; set; }
    public int ReceiptPaperWidth { get; set; } = 80;
    public string? ReceiptHeaderText { get; set; }
    public string? ReceiptFooterText { get; set; }
    public string ReceiptSortMode { get; set; } = "order";

    /// <summary>Print the company logo (ReportLogoUrl, else LoginLogoUrl) at the top of the receipt.</summary>
    public bool ReceiptShowLogo { get; set; } = true;
    /// <summary>Logo width on the receipt, as a percentage of the paper width (20–100).</summary>
    public int ReceiptLogoWidth { get; set; } = 50;
    /// <summary>Where the social links are printed: "top" (under the address) or "bottom" (above the footer note).</summary>
    public string ReceiptSocialPosition { get; set; } = "top";
    /// <summary>Note printed under every gifted product, e.g. "Müəssisədən hədiyyə".</summary>
    public string? ReceiptGiftNote { get; set; }
    /// <summary>Font size (px on the printed image) of the gift note.</summary>
    public int ReceiptGiftNoteFontSize { get; set; } = 18;
    public bool TouchScreenMode { get; set; }

    public bool AskGuestCountOnOpen { get; set; }
    public bool SingleWaiterMode { get; set; }

    public decimal? DefaultVatPercent { get; set; }

    /// <summary>Days left of the licence (same count as the POS header badge).</summary>
    public int? LicenseDaysLeft { get; set; }

    /// <summary>Our phone from the admin panel's contacts (PlatformContacts), shown as "Servis xidməti" on the POS sign-in screen.</summary>
    public string? ServicePhone { get; set; }

    /// <summary>Our working hours from the same contacts (for example "7/24"), shown under the phone.</summary>
    public string? ServiceWorkHours { get; set; }
}
