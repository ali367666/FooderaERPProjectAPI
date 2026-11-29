using Application.StockAssets.Dtos.Response;
using MediatR;

namespace Application.StockAssets.Queries.GetStockAssetHistory;

public record GetStockAssetHistoryQuery(DateTime? From, DateTime? To, int? StockItemId) : IRequest<List<StockAssetOperationResponse>>;
