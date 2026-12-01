using Application.Restaurant.Dtos.Response;
using MediatR;

namespace Application.Restaurant.Queries.GetBranchCards;

public record GetBranchCardsQuery() : IRequest<BranchCards>;
