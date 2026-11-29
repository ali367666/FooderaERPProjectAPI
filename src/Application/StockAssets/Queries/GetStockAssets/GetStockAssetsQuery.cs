using Application.StockAssets.Dtos.Response;
using MediatR;

namespace Application.StockAssets.Queries.GetStockAssets;

// ---- Queries and commands ------------------------------------------------------------------

/// <summary>Non-food items with their stock; with <paramref name="AllTypes"/> every stock item (the stock page).</summary>
public record GetStockAssetsQuery(bool AllTypes = false) : IRequest<StockAssetListResponse>;
