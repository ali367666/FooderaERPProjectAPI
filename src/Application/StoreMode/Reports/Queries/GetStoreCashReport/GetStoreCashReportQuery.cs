using Application.StoreMode.Reports.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreCashReport;

public record GetStoreCashReportQuery(DateTime From, DateTime To, int? RestaurantId) : IRequest<StoreCashReportResponse>;
