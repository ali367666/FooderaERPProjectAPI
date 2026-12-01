using Application.Orders.Dtos.Response;
using MediatR;

namespace Application.Orders.Queries.GetOrderCards;

public record GetOrderCardsQuery(int? RestaurantId) : IRequest<OrderCards>;
