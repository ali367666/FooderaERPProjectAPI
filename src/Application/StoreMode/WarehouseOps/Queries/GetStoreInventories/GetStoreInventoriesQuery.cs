using Application.StoreMode.Dtos.Response;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Queries.GetStoreInventories;

public record GetStoreInventoriesQuery(int? WarehouseId, StoreInventoryStatus? Status) : IRequest<List<StoreInventoryResponse>>;
