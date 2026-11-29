using Application.StockItem.Dtos.Response;
using MediatR;

namespace Application.StockItem.Queries.GetStockItemCards;

public record GetStockItemCardsQuery() : IRequest<StockItemCards>;
