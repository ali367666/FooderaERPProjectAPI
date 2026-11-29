using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Responce;
using Application.WarehouseStock.Dtos.Response;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.WarehouseStock.Queries.SearchBalances;

public class SearchWarehouseStockBalancesQueryHandler
    : IRequestHandler<SearchWarehouseStockBalancesQuery, BaseResponse<List<WarehouseStockBalanceResponse>>>
{
    private readonly IWarehouseStockRepository _warehouseStockRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly ILogger<SearchWarehouseStockBalancesQueryHandler> _logger;

    private readonly IStockItemRepository _stockItemRepository;

    public SearchWarehouseStockBalancesQueryHandler(
        IWarehouseStockRepository warehouseStockRepository,
        ICurrentUserService currentUserService,
        ILogger<SearchWarehouseStockBalancesQueryHandler> logger,
        IStockItemRepository stockItemRepository)
    {
        _stockItemRepository = stockItemRepository;
        _warehouseStockRepository = warehouseStockRepository;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<BaseResponse<List<WarehouseStockBalanceResponse>>> Handle(
        SearchWarehouseStockBalancesQuery request,
        CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.IsSuperAdmin ? request.CompanyId : _currentUserService.CompanyId;

        var rows = await _warehouseStockRepository.SearchAsync(
            companyId,
            request.WarehouseId,
            request.StockItemId,
            request.Search,
            cancellationToken);

        var response = rows.Select(x => new WarehouseStockBalanceResponse
        {
            Id = x.Id,
            CompanyId = x.CompanyId,
            WarehouseId = x.WarehouseId,
            WarehouseName = x.Warehouse.Name,
            StockItemId = x.StockItemId,
            StockItemName = x.StockItem.Name,
            Quantity = x.Quantity,
            UnitId = x.UnitId
        }).ToList();

        var ids = response.Select(x => x.StockItemId).Distinct().ToList();
        var figures = await _stockItemRepository.GetFiguresAsync(ids, cancellationToken);
        var totals = await _stockItemRepository.GetStockQuantitiesAsync(ids, cancellationToken);
        foreach (var row in response)
        {
            var (cost, minimum) = figures.GetValueOrDefault(row.StockItemId);
            row.UnitName = StockLabels.Unit((Domain.Enums.UnitOfMeasure)row.UnitId);
            row.UnitCostAzn = cost;
            row.ValueAzn = Math.Round(row.Quantity * cost, 2, MidpointRounding.AwayFromZero);
            row.MinimumStock = minimum;
            row.TotalQuantity = totals.GetValueOrDefault(row.StockItemId);
            row.Level = StockLabels.Level(row.TotalQuantity, minimum);
        }

        _logger.LogInformation(
            "SearchWarehouseStockBalances: company {CompanyId}, count {Count}",
            companyId,
            response.Count);

        return BaseResponse<List<WarehouseStockBalanceResponse>>.Ok(response);
    }
}
