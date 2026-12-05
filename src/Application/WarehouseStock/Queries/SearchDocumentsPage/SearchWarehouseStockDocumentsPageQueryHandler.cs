using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Responce;
using Application.WarehouseStock.Dtos.Response;
using MediatR;

namespace Application.WarehouseStock.Queries.SearchDocumentsPage;

public class SearchWarehouseStockDocumentsPageQueryHandler
    : IRequestHandler<SearchWarehouseStockDocumentsPageQuery, BaseResponse<PagedResponse<WarehouseStockDocumentSummaryResponse>>>
{
    private readonly IWarehouseStockDocumentRepository _documentRepository;
    private readonly ICurrentUserService _currentUserService;

    public SearchWarehouseStockDocumentsPageQueryHandler(
        IWarehouseStockDocumentRepository documentRepository,
        ICurrentUserService currentUserService)
    {
        _documentRepository = documentRepository;
        _currentUserService = currentUserService;
    }

    public async Task<BaseResponse<PagedResponse<WarehouseStockDocumentSummaryResponse>>> Handle(
        SearchWarehouseStockDocumentsPageQuery request,
        CancellationToken cancellationToken)
    {
        // A tenant only ever sees its own company; the SuperAdmin picks one or, with no company, sees every company.
        int? companyId = !_currentUserService.IsSuperAdmin
            ? _currentUserService.CompanyId
            : request.CompanyId > 0 ? request.CompanyId : null;
        var (page, pageSize, skip) = PageRequest.Normalize(request.Page, request.PageSize);

        var (documents, lineCounts, total) = await _documentRepository.SearchPageAsync(
            companyId, request.Search, request.WarehouseId, request.FromUtc, request.ToUtc, skip, pageSize, cancellationToken);

        return BaseResponse<PagedResponse<WarehouseStockDocumentSummaryResponse>>.Ok(new PagedResponse<WarehouseStockDocumentSummaryResponse>
        {
            Items = documents.Select(x => new WarehouseStockDocumentSummaryResponse
            {
                Id = x.Id,
                DocumentNo = x.DocumentNo,
                WarehouseId = x.WarehouseId,
                WarehouseName = x.Warehouse?.Name ?? string.Empty,
                CompanyId = x.CompanyId,
                CreatedAtUtc = x.CreatedAtUtc,
                Status = (int)x.Status,
                LineCount = lineCounts.GetValueOrDefault(x.Id)
            }).ToList(),
            TotalCount = total,
            Page = page,
            PageSize = pageSize,
        });
    }
}
