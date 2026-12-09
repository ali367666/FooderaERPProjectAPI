using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Responce;
using Application.StockMovements.Dtos.Response;
using MediatR;

namespace Application.StockMovements.Queries.SearchStockMovements;

public class SearchStockMovementsQueryHandler
    : IRequestHandler<SearchStockMovementsQuery, BaseResponse<List<StockMovementListItemResponse>>>
{
    private readonly IStockMovementRepository _stockMovementRepository;
    private readonly ICurrentUserService _currentUserService;

    public SearchStockMovementsQueryHandler(
        IStockMovementRepository stockMovementRepository,
        ICurrentUserService currentUserService)
    {
        _stockMovementRepository = stockMovementRepository;
        _currentUserService = currentUserService;
    }

    public async Task<BaseResponse<List<StockMovementListItemResponse>>> Handle(
        SearchStockMovementsQuery request,
        CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.IsSuperAdmin ? request.CompanyId : _currentUserService.CompanyId;

        var rows = await _stockMovementRepository.SearchByCompanyAsync(
            companyId,
            request.Search,
            request.FromUtc,
            cancellationToken);

        var data = rows.Select(StockMovementListItemMapper.ToResponse).ToList();

        return BaseResponse<List<StockMovementListItemResponse>>.Ok(data);
    }
}
