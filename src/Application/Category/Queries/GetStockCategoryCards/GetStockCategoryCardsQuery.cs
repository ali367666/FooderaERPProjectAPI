using Application.StockCategory.Dtos.Response;
using MediatR;

namespace Application.StockCategory.Queries.GetStockCategoryCards;

public record GetStockCategoryCardsQuery() : IRequest<StockCategoryCards>;
