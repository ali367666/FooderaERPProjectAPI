namespace Domain.Enums;

public enum StoreLedgerEntryType
{
    OpeningBalance = 1,
    Purchase = 2,
    PurchaseReturn = 3,
    SupplierPayment = 4,
    Adjustment = 5,
    PurchaseCancel = 6,
    CreditSale = 7,
    CustomerPayment = 8,
    SaleReturnCredit = 9,
    /// <summary>A payment cancelled by a counter entry.</summary>
    PaymentReversal = 10
}
