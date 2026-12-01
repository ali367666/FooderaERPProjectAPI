using Application.Counterparty.Dtos.Response;
using MediatR;

namespace Application.Counterparty.Queries.GetCounterpartyCards;

public record GetCounterpartyCardsQuery() : IRequest<CounterpartyCards>;
