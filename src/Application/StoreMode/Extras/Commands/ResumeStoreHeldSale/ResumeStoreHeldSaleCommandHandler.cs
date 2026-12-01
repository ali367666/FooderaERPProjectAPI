using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Extras.Commands.ResumeStoreHeldSale;

public class ResumeStoreHeldSaleCommandHandler : StoreExtrasHandlerBase, IRequestHandler<ResumeStoreHeldSaleCommand, StoreHeldSaleResponse>
{
    public ResumeStoreHeldSaleCommandHandler(
        IStoreRepository repository, ICurrentUserService currentUser, Application.StoreMode.Pricing.StorePricingService pricing)
        : base(repository, currentUser, pricing)
    {
    }

    public async Task<StoreHeldSaleResponse> Handle(ResumeStoreHeldSaleCommand command, CancellationToken ct)
    {
        var held = await _repository.GetHeldSaleAsync(command.Id, _currentUser.CompanyId, ct)
            ?? throw new NotFoundException("Saxlanmış satış tapılmadı (artıq götürülüb ola bilər).");
        var names = await _repository.GetUserNamesAsync(new[] { held.CashierUserId }, ct);
        var response = MapHeld(held, names);

        _repository.RemoveHeldSale(held);
        await _repository.SaveChangesAsync(ct);
        return response;
    }
}
