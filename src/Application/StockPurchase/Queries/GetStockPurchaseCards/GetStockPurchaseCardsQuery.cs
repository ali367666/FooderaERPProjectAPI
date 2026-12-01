using Application.StockPurchase.Dtos.Response;
using MediatR;

namespace Application.StockPurchase.Queries.GetStockPurchaseCards;

public record GetStockPurchaseCardsQuery() : IRequest<StockPurchaseCards>;
