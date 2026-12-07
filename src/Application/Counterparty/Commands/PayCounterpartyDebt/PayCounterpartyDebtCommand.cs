using Application.Counterparty.Dtos;
using Application.Counterparty.Dtos.Request;
using MediatR;

namespace Application.Counterparty.Commands.PayCounterpartyDebt;

public record PayCounterpartyDebtCommand(int Id, PayCounterpartyDebtRequest Request) : IRequest<CounterpartyResponse>;
