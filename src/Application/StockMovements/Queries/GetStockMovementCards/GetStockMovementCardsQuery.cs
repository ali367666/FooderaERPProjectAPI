using Application.StockMovements.Dtos.Response;
using MediatR;

namespace Application.StockMovements.Queries.GetStockMovementCards;

public record GetStockMovementCardsQuery(DateTime? From, DateTime? To) : IRequest<StockMovementCards>;
