using Application.Finance.Dtos;
using MediatR;

namespace Application.Finance.Commands.UpdateFinanceEntry;

public record UpdateFinanceEntryCommand(int Id, SaveFinanceEntryRequest Request) : IRequest<FinanceEntryResponse>;
