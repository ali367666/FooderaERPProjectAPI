namespace Application.StoreMode.Dtos.Response;

public class StoreSettingsResponse
{
    public bool AllowNegativeStock { get; set; }

    /// <summary>A sale discount above this percent needs a manager's approval.</summary>
    public decimal MaxDiscountPercent { get; set; } = 10m;

    /// <summary>Bonus earned as a percent of what the customer really paid; 0 switches bonus off.</summary>
    public decimal BonusEarnPercent { get; set; }

    /// <summary>The most of a sale that may be paid with bonus, in percent.</summary>
    public decimal BonusMaxPaymentPercent { get; set; } = 50m;

    /// <summary>Bonus unused for this many days expires; 0 means never.</summary>
    public int BonusExpiryDays { get; set; }

    /// <summary>Sales are registered with a fiscal device.</summary>
    public bool FiscalEnabled { get; set; }

    public int ReceiptWidthMm { get; set; } = 80;
    public string? ReceiptHeader { get; set; }
    public string? ReceiptFooter { get; set; }
    public bool AllowReceiptlessSale { get; set; }
    public int QuickSlotCount { get; set; } = 50;
    public int QuickSlotPageSize { get; set; } = 50;
}
