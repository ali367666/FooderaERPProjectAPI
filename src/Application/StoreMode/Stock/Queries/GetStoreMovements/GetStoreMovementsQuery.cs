using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Stock.Queries.GetStoreMovements;

public record GetStoreMovementsQuery(int? WarehouseId, int? ProductId, DateTime? From, DateTime? To, int Take)
    : IRequest<List<StoreStockMovementResponse>>;
