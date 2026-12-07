using Application.StoreMode.Reports.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreProductFlow;

/// <summary>
/// The goods flow (mal axını): for every product in every warehouse the stock at the start of the period, what each kind of movement did to it
/// (purchase, sale, returns, transfers, adjustments, waste, own use) and the stock at the end - in pieces and in cost value - from the movement ledger.
/// </summary>
public record GetStoreProductFlowQuery(DateTime From, DateTime To, int? WarehouseId, int? CategoryId, int? ProductId, int? RestaurantId = null) : IRequest<StoreProductFlowResponse>;
