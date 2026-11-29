using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.RestaurantTables.Dtos.Response;
using MediatR;

namespace Application.RestaurantTables.Queries.GetTableCards;

public class GetTableCardsQueryHandler : IRequestHandler<GetTableCardsQuery, TableCards>
{
    private readonly IRestaurantTableRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetTableCardsQueryHandler(IRestaurantTableRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public Task<TableCards> Handle(GetTableCardsQuery query, CancellationToken ct)
        => _repository.GetCardsAsync(_currentUser.CompanyId, query.RestaurantId, query.Type, ct);
}
