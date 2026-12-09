using Application.Common.Responce;
using Application.WarehouseStock.Dtos.Response;
using MediatR;

namespace Application.WarehouseStock.Queries.SearchDocumentsPage;

public record SearchWarehouseStockDocumentsPageQuery(
    int CompanyId, string? Search, int? WarehouseId, DateTime? FromUtc, DateTime? ToUtc, int Page, int PageSize)
    : IRequest<BaseResponse<PagedResponse<WarehouseStockDocumentSummaryResponse>>>;
