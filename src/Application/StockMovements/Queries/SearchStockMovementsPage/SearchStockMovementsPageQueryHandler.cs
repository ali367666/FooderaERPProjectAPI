using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Responce;
using Application.StockMovements.Dtos.Response;
using MediatR;

namespace Application.StockMovements.Queries.SearchStockMovementsPage;

public class SearchStockMovementsPageQueryHandler
    : IRequestHandler<SearchStockMovementsPageQuery, BaseResponse<PagedResponse<StockMovementListItemResponse>>>
{
    private readonly IStockMovementRepository _stockMovementRepository;
    private readonly ICurrentUserService _currentUserService;

    public SearchStockMovementsPageQueryHandler(
        IStockMovementRepository stockMovementRepository,
        ICurrentUserService currentUserService)
    {
        _stockMovementRepository = stockMovementRepository;
        _currentUserService = currentUserService;
    }

    public async Task<BaseResponse<PagedResponse<StockMovementListItemResponse>>> Handle(
        SearchStockMovementsPageQuery request,
        CancellationToken cancellationToken)
    {
        // A tenant only ever sees its own company; the SuperAdmin picks one or, with no company, sees every company.
        int? companyId = !_currentUserService.IsSuperAdmin
            ? _currentUserService.CompanyId
            : request.CompanyId > 0 ? request.CompanyId : null;
        var (page, pageSize, skip) = PageRequest.Normalize(request.Page, request.PageSize);

        var (rows, total) = await _stockMovementRepository.SearchPageAsync(
            companyId, request.Search, request.FromUtc, request.ToUtc, skip, pageSize, cancellationToken);

        return BaseResponse<PagedResponse<StockMovementListItemResponse>>.Ok(new PagedResponse<StockMovementListItemResponse>
        {
            Items = rows.Select(StockMovementListItemMapper.ToResponse).ToList(),
            TotalCount = total,
            Page = page,
            PageSize = pageSize,
        });
    }
}
