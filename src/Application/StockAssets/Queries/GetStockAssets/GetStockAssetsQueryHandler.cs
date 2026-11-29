using Application.StockAssets.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StockAssets.Queries.GetStockAssets;

public class GetStockAssetsQueryHandler : IRequestHandler<GetStockAssetsQuery, StockAssetListResponse>
{
    private readonly IStockAssetRepository _assets;
    private readonly ICurrentUserService _currentUser;

    public GetStockAssetsQueryHandler(IStockAssetRepository assets, ICurrentUserService currentUser)
    {
        _assets = assets;
        _currentUser = currentUser;
    }

    public async Task<StockAssetListResponse> Handle(GetStockAssetsQuery query, CancellationToken ct)
    {
        var items = await _assets.GetAssetItemsAsync(_currentUser.CompanyId, query.AllTypes, ct);
        var rows = items.Select(i =>
        {
            var warehouses = i.WarehouseStocks
                .Where(w => w.Quantity != 0)
                .OrderBy(w => w.Warehouse.Name)
                .Select(w => new StockAssetWarehouseResponse { WarehouseId = w.WarehouseId, WarehouseName = w.Warehouse.Name, Quantity = w.Quantity })
                .ToList();
            var total = i.WarehouseStocks.Sum(w => w.Quantity);
            var cost = i.AverageCostAzn ?? i.LastPurchasePriceAzn;
            return new StockAssetResponse
            {
                StockItemId = i.Id,
                Name = i.Name,
                Barcode = i.Barcode,
                CategoryId = i.CategoryId,
                Type = i.Type,
                CategoryName = i.Category?.Name ?? string.Empty,
                Unit = i.Unit,
                TotalQuantity = total,
                AverageCostAzn = cost,
                ValueAzn = Math.Round(total * (cost ?? 0m), 2),
                Warehouses = warehouses,
            };
        }).ToList();

        return new StockAssetListResponse { TotalValueAzn = rows.Sum(r => r.ValueAzn), Items = rows };
    }
}
