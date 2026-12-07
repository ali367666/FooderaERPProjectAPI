using Application.StoreMode.Reports.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreProductFlowLines;

/// <summary>The movement lines of one product behind a flow row.</summary>
public record GetStoreProductFlowLinesQuery(int ProductId, DateTime From, DateTime To, int? WarehouseId, int? RestaurantId = null) : IRequest<List<StoreProductFlowLineResponse>>;
