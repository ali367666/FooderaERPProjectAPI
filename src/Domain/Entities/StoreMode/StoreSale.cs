using Domain.Common;
using Domain.Enums;

namespace Domain.Entities.StoreMode;

/// <summary>
/// A completed sale. Created in one transaction together with its stock movements; never deleted, only
/// cancelled. <see cref="OperationId"/> makes a resent request create nothing twice.
/// </summary>
public class StoreSale : CompanyEntity<int>
{
    public string DocumentNo { get; set; } = default!;

    /// <summary>Sent by the client; a second sale with the same id is refused and the first returned.</summary>
    public Guid OperationId { get; set; }

    public int RestaurantId { get; set; }
    public int WarehouseId { get; set; }
    public int StoreCashRegisterId { get; set; }
    public StoreCashRegister StoreCashRegister { get; set; } = default!;
    public int StoreCashShiftId { get; set; }
    public StoreCashShift StoreCashShift { get; set; } = default!;

    public StoreSaleStatus Status { get; set; } = StoreSaleStatus.Completed;

    /// <summary>The customer card the sale was made on (bonus, credit); null for an anonymous sale.</summary>
    public int? StoreCustomerId { get; set; }
    public StoreCustomer? StoreCustomer { get; set; }

    /// <summary>Bonus earned on the sale, bonus paid with, and the part left on the customer's account (AZN).</summary>
    public decimal BonusEarned { get; set; }
    public decimal BonusSpent { get; set; }
    public decimal DebtAmount { get; set; }

    /// <summary>Sum of the lines before any discount (AZN).</summary>
    public decimal SubTotal { get; set; }
    public decimal DiscountTotal { get; set; }

    /// <summary>VAT contained in <see cref="Total"/>.</summary>
    public decimal VatTotal { get; set; }
    public decimal Total { get; set; }

    /// <summary>All payments taken, including the cash handed over.</summary>
    public decimal PaidTotal { get; set; }

    /// <summary>Cash given back to the customer.</summary>
    public decimal ChangeAmount { get; set; }

    public string? Note { get; set; }

    public DateTime? CancelledAtUtc { get; set; }
    public int? CancelledByUserId { get; set; }
    public string? CancelReason { get; set; }

    /// <summary>Where the sale stands with the fiscal device; the sale itself stands whatever the device answers.</summary>
    public StoreFiscalStatus FiscalStatus { get; set; } = StoreFiscalStatus.NotRequired;

    /// <summary>Sold without printing a receipt (allowed by the company rule and the cashier's permission); the sale is recorded all the same.</summary>
    public bool IsReceiptless { get; set; }
    /// <summary>
    /// Rung through the fiscal (tax) register: the till's lamp was on, or the company sends every sale there. Only
    /// such a sale shows its VAT on the receipt.
    /// </summary>
    public bool IsFiscal { get; set; }

    /// <summary>Made on the wholesale screen of the admin panel (topdan satış): wholesale prices, a customer, partly or wholly on credit.</summary>
    public bool IsWholesale { get; set; }
    public string? FiscalReceiptNo { get; set; }
    public string? FiscalError { get; set; }

    public ICollection<StoreSaleLine> Lines { get; set; } = new List<StoreSaleLine>();
    public ICollection<StoreSalePayment> Payments { get; set; } = new List<StoreSalePayment>();
}
