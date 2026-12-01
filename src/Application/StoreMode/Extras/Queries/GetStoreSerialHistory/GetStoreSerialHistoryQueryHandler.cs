using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Extras.Queries.GetStoreSerialHistory;

public class GetStoreSerialHistoryQueryHandler : StoreExtrasHandlerBase, IRequestHandler<GetStoreSerialHistoryQuery, StoreSerialUnitResponse>
{
    public GetStoreSerialHistoryQueryHandler(
        IStoreRepository repository, ICurrentUserService currentUser, Application.StoreMode.Pricing.StorePricingService pricing)
        : base(repository, currentUser, pricing)
    {
    }

    public async Task<StoreSerialUnitResponse> Handle(GetStoreSerialHistoryQuery query, CancellationToken ct)
    {
        var unit = await _repository.GetSerialUnitWithHistoryAsync(query.Id, _currentUser.CompanyId, ct)
            ?? throw new NotFoundException("Serial nömrə tapılmadı.");
        return MapSerial(unit, true);
    }
}
