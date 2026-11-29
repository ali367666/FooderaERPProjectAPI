using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.QrMenu.Dtos.Response;
using MediatR;

namespace Application.QrMenu.Queries.GetQrMenuCards;

public class GetQrMenuCardsQueryHandler : IRequestHandler<GetQrMenuCardsQuery, QrMenuCards>
{
    private readonly IQrMenuRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetQrMenuCardsQueryHandler(IQrMenuRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public Task<QrMenuCards> Handle(GetQrMenuCardsQuery query, CancellationToken ct)
    {
        var now = BusinessTime.Now;
        var monthFromUtc = BusinessTime.ToUtc(new DateTime(now.Year, now.Month, 1));
        return _repository.GetCardsAsync(_currentUser.CompanyId, monthFromUtc, ct);
    }
}
