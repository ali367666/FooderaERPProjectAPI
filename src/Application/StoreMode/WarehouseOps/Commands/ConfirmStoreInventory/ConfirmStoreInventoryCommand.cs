using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Commands.ConfirmStoreInventory;

public record ConfirmStoreInventoryCommand(int Id) : IRequest<StoreInventoryResponse>;
