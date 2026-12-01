using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Commands.SaveStoreTransfer;

public record SaveStoreTransferCommand(int? Id, SaveStoreTransferRequest Request) : IRequest<StoreTransferResponse>;
