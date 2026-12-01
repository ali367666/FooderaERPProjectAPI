using Application.StoreMode.Cash.Dtos;
using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.StoreMode.Cash.Queries.GetStoreShifts;

public class GetStoreShiftsQueryHandler : StoreCashHandlerBase, IRequestHandler<GetStoreShiftsQuery, List<StoreShiftResponse>>
{
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public GetStoreShiftsQueryHandler(
        IStoreRepository repository, IStoreCustomerRepository customers, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
        : base(repository, customers, currentUser)
    {
        _access = access;
    }

    public async Task<List<StoreShiftResponse>> Handle(GetStoreShiftsQuery query, CancellationToken ct)
    {
        DateTime? fromUtc = query.From is { } f ? ReportPeriodResolver.StoreFromUtc(f) : null;
        DateTime? toUtc = query.To is { } t ? ReportPeriodResolver.StoreToUtc(t) : null;

        int? shiftId = null;
        if (!string.IsNullOrWhiteSpace(query.Code))
        {
            // A document code finds that document whatever its date.
            var digits = new string(query.Code.Where(char.IsDigit).ToArray());
            if (!int.TryParse(digits, out var parsed))
                return new List<StoreShiftResponse>();
            shiftId = parsed;
            fromUtc = null;
            toUtc = null;
        }

        var shifts = await _repository.SearchShiftsAsync(
            _currentUser.CompanyId, query.RegisterId, fromUtc, toUtc, ct, query.CashierUserId, shiftId);
        if (await _access.AllowedBranchesAsync(ct) is { } allowedBranches)
            shifts = shifts.Where(s => allowedBranches.Contains(s.RestaurantId)).ToList();
        var names = await _repository.GetUserNamesAsync(shifts.Select(s => s.CashierUserId), ct);
        return shifts.Select(s => StoreShiftMapper.ToResponse(s, names)).ToList();
    }
}
