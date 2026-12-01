using Application.Kitchen.Dtos.Response;
using MediatR;

namespace Application.Kitchen.Queries.GetKitchenCards;

public record GetKitchenCardsQuery(int? RestaurantId) : IRequest<KitchenCards>;
