using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Extras.Commands.DiscardStoreHeldSale;

public class DiscardStoreHeldSaleCommandHandler : StoreExtrasHandlerBase, IRequestHandler<DiscardStoreHeldSaleCommand, bool>
{
    public DiscardStoreHeldSaleCommandHandler(
        IStoreRepository repository, ICurrentUserService currentUser, Application.StoreMode.Pricing.StorePricingService pricing)
        : base(repository, currentUser, pricing)
    {
    }

    public async Task<bool> Handle(DiscardStoreHeldSaleCommand command, CancellationToken ct)
    {
        var held = await _repository.GetHeldSaleAsync(command.Id, _currentUser.CompanyId, ct)
            ?? throw new NotFoundException("Saxlanmış satış tapılmadı.");
        _repository.RemoveHeldSale(held);
        await _repository.SaveChangesAsync(ct);
        return true;
    }
}
