using Domain.Common;
using Domain.Enums;

namespace Domain.Entities.StoreMode;

/// <summary>Goods handed back against an earlier sale. It points at that sale and cannot return more than was sold.</summary>
public class StoreSaleReturn : CompanyEntity<int>
{
    public string DocumentNo { get; set; } = default!;
    public Guid OperationId { get; set; }

    public int StoreSaleId { get; set; }
    public StoreSale StoreSale { get; set; } = default!;

    public int RestaurantId { get; set; }
    public int WarehouseId { get; set; }
    public int StoreCashRegisterId { get; set; }
    public StoreCashRegister StoreCashRegister { get; set; } = default!;

    /// <summary>The shift of the till the goods were taken back at (its cash is what the refund comes out of).</summary>
    public int StoreCashShiftId { get; set; }
    public StoreCashShift StoreCashShift { get; set; } = default!;

    public string Reason { get; set; } = default!;

    /// <summary>Value of the returned goods (AZN).</summary>
    public decimal TotalAmount { get; set; }

    /// <summary>What was paid back in cash or to the card; less than the total when part of it paid for new goods in an exchange.</summary>
    public decimal RefundAmount { get; set; }
    public StorePaymentMethod RefundMethod { get; set; } = StorePaymentMethod.Cash;

    /// <summary>The part of the value that cancels the customer's debt instead of being paid out.</summary>
    public decimal DebtCreditAmount { get; set; }

    /// <summary>Bonus handed back (what the returned goods were paid with) and bonus taken back (what they earned).</summary>
    public decimal BonusRefundAmount { get; set; }
    public decimal BonusClawbackAmount { get; set; }

    /// <summary>The new sale when this return was part of an exchange.</summary>
    public int? ExchangeSaleId { get; set; }
    /// <summary>What the fiscal register answered; NotRequired when the original sale was not fiscal.</summary>
    public StoreFiscalStatus FiscalStatus { get; set; } = StoreFiscalStatus.NotRequired;
    public string? FiscalReceiptNo { get; set; }
    public string? FiscalError { get; set; }

    public ICollection<StoreSaleReturnLine> Lines { get; set; } = new List<StoreSaleReturnLine>();
}
