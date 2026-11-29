using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reservations.Dtos.Response;
using MediatR;

namespace Application.Reservations.Queries.GetReservationCards;

public class GetReservationCardsQueryHandler : IRequestHandler<GetReservationCardsQuery, ReservationCards>
{
    private readonly IReservationRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetReservationCardsQueryHandler(IReservationRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public Task<ReservationCards> Handle(GetReservationCardsQuery query, CancellationToken ct)
        => _repository.GetCardsAsync(_currentUser.CompanyId, query.RestaurantId, (query.Date ?? BusinessTime.Now).Date, ct);
}
