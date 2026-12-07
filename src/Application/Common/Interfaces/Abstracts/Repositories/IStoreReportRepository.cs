using Application.StoreMode.Reports.Models;
using Domain.Enums;

namespace Application.Common.Interfaces.Abstracts.Repositories;

/// <summary>Flat, read-only rows for the store reports; the report handlers group and total them.</summary>
public interface IStoreReportRepository
{
    Task<List<SaleLineRow>> GetSaleLinesAsync(
        int companyId, DateTime fromUtc, DateTime toUtcExclusive, int? restaurantId, int? warehouseId,
        int? cashierUserId, int? categoryId, int? productId, CancellationToken ct, IReadOnlyCollection<int>? branchIds = null);

    /// <summary>Every completed sale line of the period with its customer, till, document and (last purchase) supplier, for the grouped sales report.</summary>
    Task<List<SaleDetailRow>> GetSaleDetailLinesAsync(
        int companyId, DateTime fromUtc, DateTime toUtcExclusive, IReadOnlyCollection<int>? branchIds,
        IReadOnlyCollection<int>? customerIds, IReadOnlyCollection<int>? registerIds, IReadOnlyCollection<int>? productIds, CancellationToken ct);

    Task<List<SaleHeaderRow>> GetSaleHeadersAsync(
        int companyId, DateTime fromUtc, DateTime toUtcExclusive, int? restaurantId, int? warehouseId, int? cashierUserId, CancellationToken ct, IReadOnlyCollection<int>? branchIds = null);

    Task<List<ReturnRow>> GetReturnsAsync(
        int companyId, DateTime fromUtc, DateTime toUtcExclusive, int? restaurantId, int? warehouseId, CancellationToken ct, IReadOnlyCollection<int>? branchIds = null);

    Task<List<CashMovementRow>> GetCashMovementsAsync(
        int companyId, DateTime fromUtc, DateTime toUtcExclusive, int? restaurantId, CancellationToken ct, IReadOnlyCollection<int>? branchIds = null);

    Task<List<MovementRow>> GetMovementsAsync(
        int companyId, DateTime fromUtc, DateTime toUtcExclusive, int? warehouseId, CancellationToken ct, IReadOnlyCollection<int>? warehouseIds = null);

    /// <summary>Products that exist, are active and have no completed sale in the period.</summary>
    Task<List<UnsoldProductRow>> GetUnsoldProductsAsync(
        int companyId, DateTime fromUtc, DateTime toUtcExclusive, int? warehouseId, int take, CancellationToken ct,
        int? restaurantId = null, IReadOnlyCollection<int>? warehouseIds = null);

    Task<List<CreditSaleRow>> GetCustomerLedgerAsync(int companyId, CancellationToken ct);

    /// <summary>Each customer's bonus balance from all entries made before the given moment (all entries when null).</summary>
    /// <summary>Per warehouse and product: stock before the period, what came in and went out during it (quantity and cost value), from the movement ledger.</summary>
    Task<List<StockSummaryRow>> GetStockSummaryAsync(
        int companyId, DateTime fromUtc, DateTime toUtcExclusive, int? warehouseId, IReadOnlyCollection<int>? warehouseIds, int? categoryId, CancellationToken ct);

    /// <summary>
    /// Per warehouse, product and movement kind: the signed quantity and cost value before the period (the opening) and inside it,
    /// straight from the movement ledger (the goods flow report).
    /// </summary>
    Task<List<ProductFlowRow>> GetProductFlowAsync(
        int companyId, DateTime fromUtc, DateTime toUtcExclusive, int? warehouseId, IReadOnlyCollection<int>? warehouseIds,
        int? categoryId, int? productId, CancellationToken ct);

    /// <summary>The movement lines of one product inside a period, oldest first.</summary>
    Task<List<ProductMovementLineRow>> GetProductMovementLinesAsync(
        int companyId, int productId, DateTime fromUtc, DateTime toUtcExclusive, int? warehouseId, IReadOnlyCollection<int>? warehouseIds, CancellationToken ct);

    /// <summary>Code, barcode and current sale price of the given products.</summary>
    Task<Dictionary<int, ProductInfoRow>> GetProductInfoAsync(int companyId, IReadOnlyCollection<int> productIds, CancellationToken ct);

    /// <summary>
    /// Every cash event of the tills up to the given moment: cash from sales (less change), customer cash payments, manual cash in/out,
    /// cash refunds and each till's first shift float. Amounts are signed (money in positive, money out negative).
    /// </summary>
    Task<CashLedger> GetCashLedgerAsync(int companyId, DateTime toUtcExclusive, IReadOnlyCollection<int>? branchIds, CancellationToken ct);

    Task<List<BonusRow>> GetBonusBalancesAsync(int companyId, DateTime? beforeUtc, CancellationToken ct);

    Task<List<BonusRow>> GetBonusEntriesAsync(int companyId, DateTime fromUtc, DateTime toUtcExclusive, CancellationToken ct);
}
