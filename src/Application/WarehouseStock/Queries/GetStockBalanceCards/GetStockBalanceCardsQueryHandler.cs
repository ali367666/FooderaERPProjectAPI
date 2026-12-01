using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.WarehouseStock.Dtos.Response;
using MediatR;

namespace Application.WarehouseStock.Queries.GetStockBalanceCards;

public class GetStockBalanceCardsQueryHandler : IRequestHandler<GetStockBalanceCardsQuery, StockBalanceCards>
{
    private readonly IWarehouseStockRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetStockBalanceCardsQueryHandler(IWarehouseStockRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public Task<StockBalanceCards> Handle(GetStockBalanceCardsQuery query, CancellationToken ct)
        => _repository.GetCardsAsync(_currentUser.CompanyId, ct);
}
