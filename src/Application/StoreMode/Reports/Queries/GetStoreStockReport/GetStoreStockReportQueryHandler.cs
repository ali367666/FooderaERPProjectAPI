using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Reports.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreStockReport;

public class GetStoreStockReportQueryHandler : StoreReportsHandlerBase, IRequestHandler<GetStoreStockReportQuery, StoreStockReportResponse>
{
    private readonly IStoreReportRepository _reports;
    private readonly IStoreRepository _store;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public GetStoreStockReportQueryHandler(
        IStoreReportRepository reports, IStoreRepository store, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
    {
        _reports = reports;
        _store = store;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<StoreStockReportResponse> Handle(GetStoreStockReportQuery q, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var (fromUtc, toUtc) = Bounds(q.From, q.To);

        if (q.WarehouseId is { } wid) await _access.EnsureWarehouseAsync(wid, ct);
        var balances = await _store.SearchBalancesAsync(companyId, q.WarehouseId, null, false, ct);
        var allowedWarehouses = await _access.WarehouseScopeAsync(q.RestaurantId, ct);
        if (allowedWarehouses is not null)
            balances = balances.Where(b => allowedWarehouses.Contains(b.WarehouseId)).ToList();
        if (q.CategoryId is { } categoryId)
            balances = balances.Where(b => b.StoreProduct.CategoryId == categoryId).ToList();

        // With FIFO / LIFO the stock is worth what its cost layers say, not the average cost.
        var layerValues = await _store.GetLayerStockValuesAsync(companyId, ct);

        StoreStockBalanceResponse Map(Domain.Entities.StoreMode.StoreStockBalance b) => new()
        {
            WarehouseId = b.WarehouseId,
            WarehouseName = b.Warehouse?.Name ?? string.Empty,
            ProductId = b.StoreProductId,
            ProductName = b.StoreProduct.Name,
            Sku = b.StoreProduct.Sku,
            PrimaryBarcode = b.StoreProduct.Barcodes.OrderByDescending(x => x.IsPrimary).Select(x => x.Barcode).FirstOrDefault(),
            Unit = b.StoreProduct.Unit,
            Quantity = b.Quantity,
            MinimumStock = b.StoreProduct.MinimumStock,
            IsLow = b.Quantity <= b.StoreProduct.MinimumStock,
            AverageCost = b.StoreProduct.AverageCost,
            Value = layerValues is not null && layerValues.TryGetValue((b.WarehouseId, b.StoreProductId), out var layered)
                ? layered
                : R2(b.Quantity * b.StoreProduct.AverageCost),
        };

        var rows = balances.Select(Map).ToList();
        var movements = await _reports.GetMovementsAsync(companyId, fromUtc, toUtc, q.WarehouseId, ct, allowedWarehouses);

        return new StoreStockReportResponse
        {
            TotalValue = R2(rows.Sum(r => r.Value)),
            LowStockCount = rows.Count(r => r.IsLow && r.MinimumStock > 0),
            Rows = rows,
            BelowMinimum = rows.Where(r => r.IsLow && r.MinimumStock > 0).OrderBy(r => r.Quantity - r.MinimumStock).ToList(),
            ByWarehouse = rows.GroupBy(r => r.WarehouseId).Select(g => new StoreReportRow
            {
                Key = g.Key.ToString(),
                Name = g.First().WarehouseName,
                Count = g.Count(),
                Quantity = g.Sum(r => r.Quantity),
                Amount = R2(g.Sum(r => r.Value)),
            }).OrderByDescending(r => r.Amount).ToList(),
            MovementsByType = movements.GroupBy(m => m.Type).Select(g => new StoreReportRow
            {
                Key = ((int)g.Key).ToString(),
                Name = g.Key.ToString(),
                Count = g.Count(),
                Quantity = g.Sum(m => m.Quantity),
                Amount = R2(g.Sum(m => m.Quantity * m.UnitCost)),
            }).OrderBy(r => r.Key).ToList(),
        };
    }
}
