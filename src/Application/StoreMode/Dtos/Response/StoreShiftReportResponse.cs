namespace Application.StoreMode.Dtos.Response;

/// <summary>X-Report while the shift is open (does not close it), Z-Report once it is closed.</summary>
public class StoreShiftReportResponse
{
    public StoreShiftResponse Shift { get; set; } = default!;

    /// <summary>True for a closed shift (Z-Report); false while it is open (X-Report).</summary>
    public bool IsFinal { get; set; }

    public int SalesCount { get; set; }
    public decimal GrossSales { get; set; }
    public decimal Discounts { get; set; }
    public decimal NetSales { get; set; }
    public decimal Vat { get; set; }

    public int CancelledCount { get; set; }
    public decimal CancelledTotal { get; set; }

    /// <summary>Money taken per method; cash is what stayed in the till (handed over minus change).</summary>
    public List<StorePaymentTotalResponse> Payments { get; set; } = new();

    public decimal CashIn { get; set; }
    public decimal CashOut { get; set; }
    public List<StoreCashMovementResponse> CashMovements { get; set; } = new();

    /// <summary>Debt payments taken at the till during the shift; the cash part lands in the till.</summary>
    public decimal CustomerPaymentsCash { get; set; }
    public decimal CustomerPaymentsCard { get; set; }

    public int ReturnsCount { get; set; }
    public decimal ReturnsTotal { get; set; }

    /// <summary>Refunds paid out of the till in cash.</summary>
    public decimal CashRefunds { get; set; }
    public decimal CardRefunds { get; set; }

    /// <summary>Opening cash + cash sales + cash in − cash out − cash refunds.</summary>
    public decimal ExpectedCash { get; set; }
}
