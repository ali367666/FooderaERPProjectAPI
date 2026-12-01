using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Commands.CancelStoreTransfer;

public record CancelStoreTransferCommand(int Id) : IRequest<StoreTransferResponse>;
