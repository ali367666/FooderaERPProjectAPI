using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StockItem.Dtos.Response;
using MediatR;

namespace Application.StockItem.Queries.GetStockItemCards;

public class GetStockItemCardsQueryHandler : IRequestHandler<GetStockItemCardsQuery, StockItemCards>
{
    private readonly IStockItemRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetStockItemCardsQueryHandler(IStockItemRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public Task<StockItemCards> Handle(GetStockItemCardsQuery query, CancellationToken ct)
        => _repository.GetCardsAsync(_currentUser.CompanyId, ct);
}
