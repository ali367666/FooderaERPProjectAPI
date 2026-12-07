using Application.StoreMode.Reports.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreCashSummary;

// ---- Queries -------------------------------------------------------------------------------

public record GetStoreCashSummaryQuery(DateTime From, DateTime To, int? RestaurantId = null) : IRequest<StoreCashSummaryResponse>;
