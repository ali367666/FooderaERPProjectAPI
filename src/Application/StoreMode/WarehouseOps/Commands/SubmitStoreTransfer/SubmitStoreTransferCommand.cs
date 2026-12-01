using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Commands.SubmitStoreTransfer;

public record SubmitStoreTransferCommand(int Id) : IRequest<StoreTransferResponse>;
