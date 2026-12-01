using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StockCategory.Dtos.Response;
using MediatR;

namespace Application.StockCategory.Queries.GetStockCategoryCards;

public class GetStockCategoryCardsQueryHandler : IRequestHandler<GetStockCategoryCardsQuery, StockCategoryCards>
{
    private readonly IStockCategoryRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetStockCategoryCardsQueryHandler(IStockCategoryRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public Task<StockCategoryCards> Handle(GetStockCategoryCardsQuery query, CancellationToken ct)
        => _repository.GetCardsAsync(_currentUser.CompanyId, ct);
}
