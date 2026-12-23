using MediatR;

namespace Application.Sync.Commands.SetDishPrinters;

public record SetDishPrintersCommand(int MenuItemId, int CompanyId, int? PrinterId, int? SetPrinterId) : IRequest;
