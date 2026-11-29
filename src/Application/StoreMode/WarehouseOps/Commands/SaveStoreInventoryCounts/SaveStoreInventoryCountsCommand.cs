using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Commands.SaveStoreInventoryCounts;

public record SaveStoreInventoryCountsCommand(int Id, SaveStoreInventoryCountsRequest Request) : IRequest<StoreInventoryResponse>;
