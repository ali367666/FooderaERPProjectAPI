using Domain.Common;

namespace Domain.Entities.StoreMode;

/// <summary>Company-level store rules.</summary>
public class StoreSettings : CompanyEntity<int>
{
    /// <summary>When false (the default) a sale that would take stock below zero is refused.</summary>
    public bool AllowNegativeStock { get; set; }

    /// <summary>A sale discount above this percent of the sale needs a manager's approval.</summary>
    public decimal MaxDiscountPercent { get; set; } = 10m;

    /// <summary>Bonus earned as a percent of what the customer really paid; 0 switches bonus earning off.</summary>
    public decimal BonusEarnPercent { get; set; }

    /// <summary>The most of a sale that may be paid with bonus, in percent.</summary>
    public decimal BonusMaxPaymentPercent { get; set; } = 50m;

    /// <summary>Bonus unused for this many days expires; 0 means it never does.</summary>
    public int BonusExpiryDays { get; set; }

    /// <summary>True when sales must be registered with a fiscal device (through the adapter).</summary>
    public bool FiscalEnabled { get; set; }

    /// <summary>Receipt paper width in millimetres (58 or 80).</summary>
    public int ReceiptWidthMm { get; set; } = 80;

    /// <summary>Lines printed at the top / bottom of every receipt.</summary>
    public string? ReceiptHeader { get; set; }
    public string? ReceiptFooter { get; set; }

    /// <summary>When true a cashier with the "no receipt" permission may complete a sale without printing one.</summary>
    public bool AllowReceiptlessSale { get; set; }

    /// <summary>How many quick-sale buttons the till shows (the admin decides, as many as needed; shown 50 to a page).</summary>
    public int QuickSlotCount { get; set; } = 50;

    /// <summary>How many quick-sale buttons the till shows on one page (the arrows turn the pages); the admin decides.</summary>
    public int QuickSlotPageSize { get; set; } = 50;
}
