using Application.StoreMode.Reports.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreStockReport;

public record GetStoreStockReportQuery(DateTime From, DateTime To, int? WarehouseId, int? CategoryId, int? RestaurantId = null) : IRequest<StoreStockReportResponse>;
