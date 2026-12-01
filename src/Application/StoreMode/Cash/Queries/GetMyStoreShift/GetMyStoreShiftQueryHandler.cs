using Application.StoreMode.Cash.Dtos;
using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Cash.Queries.GetMyStoreShift;

public class GetMyStoreShiftQueryHandler : StoreCashHandlerBase, IRequestHandler<GetMyStoreShiftQuery, StoreShiftResponse?>
{
    public GetMyStoreShiftQueryHandler(
        IStoreRepository repository, IStoreCustomerRepository customers, ICurrentUserService currentUser)
        : base(repository, customers, currentUser)
    {
    }

    public async Task<StoreShiftResponse?> Handle(GetMyStoreShiftQuery query, CancellationToken ct)
    {
        var shift = await _repository.GetOpenShiftForUserAsync(_currentUser.CompanyId, _currentUser.UserId, ct);
        if (shift is null)
            return null;

        var names = await _repository.GetUserNamesAsync(new[] { shift.CashierUserId }, ct);
        return StoreShiftMapper.ToResponse(shift, names);
    }
}
