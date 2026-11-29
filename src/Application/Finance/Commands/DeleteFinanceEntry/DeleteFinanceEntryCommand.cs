using MediatR;

namespace Application.Finance.Commands.DeleteFinanceEntry;

public record DeleteFinanceEntryCommand(int Id) : IRequest;
