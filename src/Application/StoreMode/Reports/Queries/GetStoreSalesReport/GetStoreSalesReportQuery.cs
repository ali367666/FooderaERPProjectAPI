using Application.StoreMode.Reports.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreSalesReport;

public record GetStoreSalesReportQuery(
    DateTime From, DateTime To, int? RestaurantId, int? WarehouseId, int? CashierUserId, int? CategoryId, int? ProductId, bool IncludeUnsold)
    : IRequest<StoreSalesReportResponse>;
