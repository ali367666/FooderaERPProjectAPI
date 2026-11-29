using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Counterparty.Dtos.Response;
using MediatR;

namespace Application.Counterparty.Queries.GetCounterpartyCards;

public class GetCounterpartyCardsQueryHandler : IRequestHandler<GetCounterpartyCardsQuery, CounterpartyCards>
{
    private readonly ICounterpartyRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetCounterpartyCardsQueryHandler(ICounterpartyRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public Task<CounterpartyCards> Handle(GetCounterpartyCardsQuery query, CancellationToken ct)
        => _repository.GetCardsAsync(_currentUser.CompanyId, ct);
}
