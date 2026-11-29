using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Discounts.Dtos.Response;
using MediatR;

namespace Application.Discounts.Queries.GetDiscountCards;

public class GetDiscountCardsQueryHandler : IRequestHandler<GetDiscountCardsQuery, DiscountCards>
{
    private readonly IDiscountRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetDiscountCardsQueryHandler(IDiscountRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public Task<DiscountCards> Handle(GetDiscountCardsQuery query, CancellationToken ct)
    {
        var now = BusinessTime.Now;
        var monthFromUtc = BusinessTime.ToUtc(new DateTime(now.Year, now.Month, 1));
        return _repository.GetCardsAsync(_currentUser.CompanyId, now.Date, monthFromUtc, ct);
    }
}
