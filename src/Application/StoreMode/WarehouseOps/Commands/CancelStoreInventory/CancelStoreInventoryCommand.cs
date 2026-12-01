using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Commands.CancelStoreInventory;

public record CancelStoreInventoryCommand(int Id) : IRequest<StoreInventoryResponse>;
