using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Restaurant.Dtos.Response;
using MediatR;

namespace Application.Restaurant.Queries.GetBranchCards;

public class GetBranchCardsQueryHandler : IRequestHandler<GetBranchCardsQuery, BranchCards>
{
    private readonly IRestaurantRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetBranchCardsQueryHandler(IRestaurantRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public Task<BranchCards> Handle(GetBranchCardsQuery query, CancellationToken ct)
        => _repository.GetCardsAsync(_currentUser.CompanyId, ct);
}
