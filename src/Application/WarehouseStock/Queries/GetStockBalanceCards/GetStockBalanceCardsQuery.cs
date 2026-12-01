using Application.WarehouseStock.Dtos.Response;
using MediatR;

namespace Application.WarehouseStock.Queries.GetStockBalanceCards;

public record GetStockBalanceCardsQuery() : IRequest<StockBalanceCards>;
