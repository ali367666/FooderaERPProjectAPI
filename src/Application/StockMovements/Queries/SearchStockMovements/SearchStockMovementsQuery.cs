using Application.Common.Responce;
using Application.StockMovements.Dtos.Response;
using MediatR;

namespace Application.StockMovements.Queries.SearchStockMovements;

/// <param name="FromUtc">Only the movements from this moment on; null means all of them.</param>
public record SearchStockMovementsQuery(int CompanyId, string? Search, DateTime? FromUtc = null)
    : IRequest<BaseResponse<List<StockMovementListItemResponse>>>;
