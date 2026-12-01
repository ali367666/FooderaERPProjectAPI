using Application.StockRequests.Dtos.Response;
using MediatR;

namespace Application.StockRequests.Queries.GetStockRequestCards;

public record GetStockRequestCardsQuery() : IRequest<StockRequestCards>;
