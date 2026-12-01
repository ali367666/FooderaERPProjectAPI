using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Commands.ReceiveStoreTransfer;

public record ReceiveStoreTransferCommand(int Id, ReceiveStoreTransferRequest Request) : IRequest<StoreTransferResponse>;
