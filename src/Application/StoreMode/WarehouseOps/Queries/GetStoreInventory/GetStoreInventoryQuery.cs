using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Queries.GetStoreInventory;

public record GetStoreInventoryQuery(int Id) : IRequest<StoreInventoryResponse>;
