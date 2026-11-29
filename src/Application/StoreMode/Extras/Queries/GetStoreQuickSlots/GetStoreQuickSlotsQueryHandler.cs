using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Extras.Queries.GetStoreQuickSlots;

public class GetStoreQuickSlotsQueryHandler : StoreExtrasHandlerBase, IRequestHandler<GetStoreQuickSlotsQuery, List<StoreQuickSlotResponse>>
{
    public GetStoreQuickSlotsQueryHandler(
        IStoreRepository repository, ICurrentUserService currentUser, Application.StoreMode.Pricing.StorePricingService pricing)
        : base(repository, currentUser, pricing)
    {
    }

    public Task<List<StoreQuickSlotResponse>> Handle(GetStoreQuickSlotsQuery query, CancellationToken ct)
        => LoadSlotsAsync(query.RegisterId, ct);
}
