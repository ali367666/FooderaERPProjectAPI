using Application.StoreMode.Reports.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreStockSummary;

public record GetStoreStockSummaryQuery(DateTime From, DateTime To, int? WarehouseId, int? CategoryId, int? RestaurantId = null) : IRequest<StoreStockSummaryResponse>;
