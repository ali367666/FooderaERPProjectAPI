using Application.StoreMode.Reports.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreCashReport;

public class GetStoreCashReportQueryHandler : StoreReportsHandlerBase, IRequestHandler<GetStoreCashReportQuery, StoreCashReportResponse>
{
    private readonly IStoreReportRepository _reports;
    private readonly IStoreRepository _store;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public GetStoreCashReportQueryHandler(
        IStoreReportRepository reports, IStoreRepository store, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
    {
        _reports = reports;
        _store = store;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<StoreCashReportResponse> Handle(GetStoreCashReportQuery q, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var (fromUtc, toUtc) = Bounds(q.From, q.To);

        var branches = await _access.AllowedBranchesAsync(ct);
        var movements = await _reports.GetCashMovementsAsync(companyId, fromUtc, toUtc, q.RestaurantId, ct, branches);
        var shifts = await _store.SearchShiftsAsync(companyId, null, fromUtc, toUtc, ct);
        var names = await _store.GetUserNamesAsync(
            movements.Select(m => m.UserId).Concat(shifts.Select(s => (int?)s.CashierUserId)).OfType<int>(), ct);

        return new StoreCashReportResponse
        {
            TotalIn = movements.Where(m => m.Type == StoreCashMovementType.In).Sum(m => m.Amount),
            TotalOut = movements.Where(m => m.Type == StoreCashMovementType.Out).Sum(m => m.Amount),
            TotalDifference = shifts.Sum(s => s.CashDifference ?? 0m),
            Movements = movements.Select(m => new StoreCashReportMovement
            {
                Id = m.Id,
                CreatedAtUtc = m.CreatedAtUtc,
                RegisterName = m.RegisterName,
                Type = m.Type,
                Amount = m.Amount,
                Reason = m.Reason,
                UserName = m.UserId is { } id && names.TryGetValue(id, out var n) ? n : null,
            }).ToList(),
            Shifts = shifts.Where(s => (q.RestaurantId == null || s.RestaurantId == q.RestaurantId) && (branches == null || branches.Contains(s.RestaurantId))).Select(s => new StoreCashReportShift
            {
                ShiftId = s.Id,
                RegisterName = s.StoreCashRegister?.Name ?? string.Empty,
                CashierName = names.GetValueOrDefault(s.CashierUserId),
                OpenedAtUtc = s.OpenedAtUtc,
                ClosedAtUtc = s.ClosedAtUtc,
                ExpectedCash = s.ExpectedCash,
                ActualCash = s.ActualCash,
                CashDifference = s.CashDifference,
            }).ToList(),
        };
    }
}
