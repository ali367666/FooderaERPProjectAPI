using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Trade.Queries.GetStorePriceHistory;

public record GetStorePriceHistoryQuery(int ProductId) : IRequest<List<StorePriceHistoryResponse>>;
