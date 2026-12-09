using Application.Analytics;
using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using Application.CashMovement.Dtos.Response;
using MediatR;

namespace Application.CashMovement.Queries.GetCashDeskSummary;

public class GetCashDeskSummaryQueryHandler : IRequestHandler<GetCashDeskSummaryQuery, CashDeskSummary>
{
    private readonly IRestaurantRepository _restaurants;
    private readonly ICompanySettingsRepository _settings;
    private readonly IShiftRepository _shifts;
    private readonly ICashMovementRepository _movements;
    private readonly ICurrentUserService _currentUser;

    public GetCashDeskSummaryQueryHandler(
        IRestaurantRepository restaurants, ICompanySettingsRepository settings, IShiftRepository shifts, ICashMovementRepository movements, ICurrentUserService currentUser)
    {
        _restaurants = restaurants;
        _settings = settings;
        _shifts = shifts;
        _movements = movements;
        _currentUser = currentUser;
    }

    public async Task<CashDeskSummary> Handle(GetCashDeskSummaryQuery query, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var restaurant = await _restaurants.GetByIdAsync(query.RestaurantId, ct);
        if (restaurant is null || !_currentUser.CanAccessCompany(restaurant.CompanyId))
            throw new NotFoundException("Filial tapılmadı.");

        // the SuperAdmin in the all-companies view has no company of their own: the branch decides it
        companyId = restaurant.CompanyId;

        var dayStart = ReportPeriodResolver.DayStartFor(await _settings.GetByCompanyIdAsync(companyId, ct));
        var dayFrom = BusinessTime.ToUtc((BusinessTime.Now - dayStart).Date + dayStart);

        var today = await _movements.GetTillTotalsAsync(companyId, query.RestaurantId, dayFrom, ct);
        var shift = await _shifts.GetOpenShiftAsync(companyId, query.RestaurantId, ct);
        decimal? drawer = null;
        if (shift is not null)
        {
            var sinceOpen = await _movements.GetTillTotalsAsync(companyId, query.RestaurantId, shift.OpenedAt, ct);
            drawer = shift.OpeningCashAmount + sinceOpen.Cash + sinceOpen.Deposits - sinceOpen.Withdrawals;
        }

        var paidByTill = today.Cash + today.Card;
        return new CashDeskSummary
        {
            CashSales = today.Cash,
            CardSales = today.Card,
            CreditSales = today.Credit,
            ReceiptCount = today.Receipts,
            Deposits = today.Deposits,
            Withdrawals = today.Withdrawals,
            NetCashBalance = today.Cash + today.Deposits - today.Withdrawals,
            HasOpenShift = shift is not null,
            CurrentDrawerBalance = drawer,
            CashPercent = SalesReportMath.Percent(today.Cash, paidByTill),
            CardPercent = SalesReportMath.Percent(today.Card, paidByTill)
        };
    }
}
