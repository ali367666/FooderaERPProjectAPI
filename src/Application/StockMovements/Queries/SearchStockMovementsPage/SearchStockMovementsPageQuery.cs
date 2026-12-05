using Application.Common.Responce;
using Application.StockMovements.Dtos.Response;
using MediatR;

namespace Application.StockMovements.Queries.SearchStockMovementsPage;

public record SearchStockMovementsPageQuery(
    int CompanyId, string? Search, DateTime? FromUtc, DateTime? ToUtc, int Page, int PageSize)
    : IRequest<BaseResponse<PagedResponse<StockMovementListItemResponse>>>;
