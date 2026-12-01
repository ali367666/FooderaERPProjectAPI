namespace Domain.Enums;

/// <summary>Why a store product's stock changed. Every change is one ledger row.</summary>
public enum StoreStockMovementType
{
    Purchase = 1,
    Sale = 2,
    SaleReturn = 3,
    PurchaseReturn = 4,
    TransferOut = 5,
    TransferIn = 6,
    AdjustmentIncrease = 7,
    AdjustmentDecrease = 8,
    Waste = 9,
    InternalUse = 10,
    /// <summary>Stock put back because a completed sale was cancelled.</summary>
    SaleCancel = 11
}
