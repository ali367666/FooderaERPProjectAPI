namespace Application.Analytics.Dtos;

public class SalesReportResponse
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }

    public decimal TotalRevenue { get; set; }
    public decimal TotalDiscount { get; set; }
    public decimal CashTotal { get; set; }
    public decimal CardTotal { get; set; }
    /// <summary>Card income split by payment bank.</summary>
    public List<SalesReportBankDto> BankBreakdown { get; set; } = new();
    public int OrderCount { get; set; }

    public List<SalesReportProductLineDto> Products { get; set; } = new();
    public List<SalesReportWaiterLineDto> Waiters { get; set; } = new();
    public List<SalesReportCategoryLineDto> Categories { get; set; } = new();
    public List<SalesReportTableLineDto> Tables { get; set; } = new();
    /// <summary>Every paid order in the period, newest first.</summary>
    public List<SalesReportReceiptDto> Receipts { get; set; } = new();
    public decimal TotalServiceCharge { get; set; }
    /// <summary>Cancelled orders and removed products in the period, newest first.</summary>
    public List<SalesReportCancellationDto> Cancellations { get; set; } = new();
    /// <summary>Gift (complimentary) products on orders paid in the period, newest first.</summary>
    public List<SalesReportGiftDto> Gifts { get; set; } = new();

    // Geri qaytarmalar — returns made within the period (by return date, like the shift Z report).
    public int ReturnCount { get; set; }
    public decimal TotalReturns { get; set; }
    public decimal CashReturns { get; set; }
    public decimal CardReturns { get; set; }
    public decimal CreditReturns { get; set; }
    /// <summary>TotalRevenue minus returns in the period.</summary>
    public decimal NetRevenue { get; set; }
    public List<SalesReportReturnLineDto> ReturnedProducts { get; set; } = new();

    /// <summary>Sold on credit (borc).</summary>
    public decimal CreditTotal { get; set; }
    /// <summary>The earlier period; the change fields are null when it had nothing to compare with.</summary>
    public SalesReportPreviousDto Previous { get; set; } = new();
    public decimal? RevenueChangePercent { get; set; }
    public decimal? CashChangePercent { get; set; }
    public decimal? CardChangePercent { get; set; }
    public List<SalesReportDayDto> Daily { get; set; } = new();

    /// <summary>The same split by hour (0–23), so a period of one day still has a trend to show.</summary>
    public List<SalesReportHourDto> Hourly { get; set; } = new();
    public List<SalesReportPaymentShareDto> PaymentMethods { get; set; } = new();
    /// <summary>Every active table with its earnings, for the floor plan / heat map.</summary>
    public List<SalesReportFloorTableDto> FloorTables { get; set; } = new();
}
