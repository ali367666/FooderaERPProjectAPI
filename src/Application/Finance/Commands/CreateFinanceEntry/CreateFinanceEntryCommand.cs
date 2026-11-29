using Application.Finance.Dtos;
using MediatR;

namespace Application.Finance.Commands.CreateFinanceEntry;

public record CreateFinanceEntryCommand(SaveFinanceEntryRequest Request) : IRequest<FinanceEntryResponse>;
