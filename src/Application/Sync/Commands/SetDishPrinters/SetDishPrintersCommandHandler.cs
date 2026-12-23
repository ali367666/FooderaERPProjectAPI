using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.Sync.Commands.SetDishPrinters;

public class SetDishPrintersCommandHandler : IRequestHandler<SetDishPrintersCommand>
{
    private readonly ILocalSyncRepository _local;

    public SetDishPrintersCommandHandler(ILocalSyncRepository local)
    {
        _local = local;
    }

    public Task Handle(SetDishPrintersCommand request, CancellationToken cancellationToken) =>
        _local.SetMenuItemPrintersAsync(
            request.MenuItemId, request.CompanyId, request.PrinterId, request.SetPrinterId, cancellationToken);
}
