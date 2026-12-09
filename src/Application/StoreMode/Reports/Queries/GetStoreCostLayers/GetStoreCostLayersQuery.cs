using Application.StoreMode.Reports.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreCostLayers;

/// <summary>The cost layers (deliveries still held) of the company's warehouse goods; there are none while it costs by the weighted average.</summary>
public record GetStoreCostLayersQuery(int? WarehouseId, int? ProductId, bool OnlyRemaining, int? RestaurantId = null) : IRequest<StoreCostLayersResponse>;
