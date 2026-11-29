using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StockRequests.Dtos.Response;
using MediatR;

namespace Application.StockRequests.Queries.GetStockRequestCards;

public class GetStockRequestCardsQueryHandler : IRequestHandler<GetStockRequestCardsQuery, StockRequestCards>
{
    private readonly IStockRequestRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetStockRequestCardsQueryHandler(IStockRequestRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public Task<StockRequestCards> Handle(GetStockRequestCardsQuery query, CancellationToken ct)
        => _repository.GetCardsAsync(_currentUser.CompanyId, ct);
}
