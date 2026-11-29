using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Commands.ShipStoreTransfer;

public record ShipStoreTransferCommand(int Id) : IRequest<StoreTransferResponse>;
