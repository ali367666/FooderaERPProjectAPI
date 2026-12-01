using Domain.Enums;

namespace Application.StoreMode.Reports;

/// <summary>What the handlers split from this feature share.</summary>
public abstract class StoreProductFlowHandlerBase
{
    protected static decimal R2(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    /// <summary>The column a movement kind belongs to.</summary>
    public static readonly string[] Buckets =
    {
        "purchase", "saleReturn", "transferIn", "adjustUp", "sale", "purchaseReturn", "transferOut", "adjustDown", "waste", "internalUse",
    };

    public static string BucketOf(StoreStockMovementType type) => type switch
    {
        StoreStockMovementType.Purchase => "purchase",
        StoreStockMovementType.Sale => "sale",
        StoreStockMovementType.SaleReturn or StoreStockMovementType.SaleCancel => "saleReturn",
        StoreStockMovementType.PurchaseReturn => "purchaseReturn",
        StoreStockMovementType.TransferIn => "transferIn",
        StoreStockMovementType.TransferOut => "transferOut",
        StoreStockMovementType.AdjustmentIncrease => "adjustUp",
        StoreStockMovementType.AdjustmentDecrease => "adjustDown",
        StoreStockMovementType.Waste => "waste",
        StoreStockMovementType.InternalUse => "internalUse",
        _ => "adjustUp",
    };
}
