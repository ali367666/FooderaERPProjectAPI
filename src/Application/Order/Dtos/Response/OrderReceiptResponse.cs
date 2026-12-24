namespace Application.Orders.Dtos;

public class OrderReceiptResponse
{
    public string ReceiptNumber { get; set; } = default!;
    public string OrderNumber { get; set; } = default!;
    public string RestaurantName { get; set; } = default!;
    public string? RestaurantAddress { get; set; }
    public string TableName { get; set; } = default!;
    /// <summary>The hall / section the table is in (zal), if any.</summary>
    public string? SectionName { get; set; }
    public string WaiterName { get; set; } = default!;
    public DateTime OpenedAt { get; set; }
    public DateTime? PaidAt { get; set; }
    /// <summary>When the guests left — payment time, else the order's close time.</summary>
    public DateTime? ClosedAt { get; set; }
    public string PaymentMethod { get; set; } = default!;
    /// <summary>Sum of the product lines (gifts count 0) — before discount and service charge.</summary>
    public decimal TotalAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal ServiceChargeAmount { get; set; }
    /// <summary>The percentage of the bill the charge was worked out from; null when it was typed as a sum.</summary>
    public decimal? ServiceChargePercent { get; set; }
    public decimal TableRentalAmount { get; set; }
    /// <summary>What the customer pays: lines − discount + service charge + table rental.</summary>
    public decimal GrandTotal { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal ChangeAmount { get; set; }
    public decimal VatAmount { get; set; }
    /// <summary>The company's VAT rate on a fiscal receipt (an item may carry its own); null on an ordinary one.</summary>
    public decimal? VatPercent { get; set; }

    /// <summary>Rung through the fiscal register — only then does the receipt carry VAT.</summary>
    public bool IsFiscal { get; set; }
    /// <summary>A <c>StoreFiscalStatus</c> value; only 2 (Confirmed) makes the printout a fiscal receipt.</summary>
    public int FiscalStatus { get; set; }
    public string? FiscalReceiptNo { get; set; }

    /// <summary>How the bill was settled — shown under the grand total. All 0 for an unpaid pre-check.</summary>
    public decimal CashPaidAmount { get; set; }
    public decimal CardPaidAmount { get; set; }
    public decimal CreditPaidAmount { get; set; }

    /// <summary>The card part split by the bank it went through; the name is null when none was recorded.</summary>
    public List<OrderReceiptCardPayment> CardPayments { get; set; } = new();

    public List<OrderReceiptLineResponse> Lines { get; set; } = new();
}
