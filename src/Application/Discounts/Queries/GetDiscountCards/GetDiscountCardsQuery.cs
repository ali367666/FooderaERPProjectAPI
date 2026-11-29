using Application.Discounts.Dtos.Response;
using MediatR;

namespace Application.Discounts.Queries.GetDiscountCards;

public record GetDiscountCardsQuery() : IRequest<DiscountCards>;
