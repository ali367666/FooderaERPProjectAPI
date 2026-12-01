using Application.StoreMode.Dtos.Response;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Queries.GetStoreTransfers;

public record GetStoreTransfersQuery(StoreTransferStatus? Status, int? WarehouseId, DateTime? From, DateTime? To)
    : IRequest<List<StoreTransferResponse>>;
