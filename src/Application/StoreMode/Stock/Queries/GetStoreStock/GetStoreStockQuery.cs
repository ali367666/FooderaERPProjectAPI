using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Stock.Queries.GetStoreStock;

public record GetStoreStockQuery(int? WarehouseId, string? Term, bool LowOnly) : IRequest<List<StoreStockBalanceResponse>>;
