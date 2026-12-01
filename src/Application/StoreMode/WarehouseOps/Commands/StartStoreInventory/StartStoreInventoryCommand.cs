using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Commands.StartStoreInventory;

public record StartStoreInventoryCommand(StartStoreInventoryRequest Request) : IRequest<StoreInventoryResponse>;
