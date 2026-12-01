using Application.Reservations.Dtos.Response;
using MediatR;

namespace Application.Reservations.Queries.GetReservationCards;

public record GetReservationCardsQuery(DateTime? Date, int? RestaurantId) : IRequest<ReservationCards>;
