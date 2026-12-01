using Application.CashMovement.Dtos.Response;
using MediatR;

namespace Application.CashMovement.Queries.GetCashDeskSummary;

public record GetCashDeskSummaryQuery(int RestaurantId) : IRequest<CashDeskSummary>;
