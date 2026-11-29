using Application.QrMenu.Dtos.Response;
using MediatR;

namespace Application.QrMenu.Queries.GetQrMenuCards;

public record GetQrMenuCardsQuery() : IRequest<QrMenuCards>;
