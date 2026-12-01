using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Queries.GetStoreTransfer;

public record GetStoreTransferQuery(int Id) : IRequest<StoreTransferResponse>;
