using Application.BackOffice;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using Domain.Constants;
using Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// The number cards of the tables, reservations, discounts, orders, kitchen and branch pages, for the caller's company
/// (the SuperAdmin: the company picked in the filter).
/// </summary>
[ApiController]
[Authorize]
public class FloorCardsController : ControllerBase
{
    private readonly IFloorCardsRepository _cards;
    private readonly ICompanySettingsRepository _settings;
    private readonly ICurrentUserService _currentUser;

    public FloorCardsController(IFloorCardsRepository cards, ICompanySettingsRepository settings, ICurrentUserService currentUser)
    {
        _cards = cards;
        _settings = settings;
        _currentUser = currentUser;
    }

    private async Task<DateTime> TodayFromUtcAsync(CancellationToken ct)
    {
        var dayStart = ReportPeriodResolver.DayStartFor(await _settings.GetByCompanyIdAsync(_currentUser.CompanyId, ct));
        return BusinessTime.ToUtc((BusinessTime.Now - dayStart).Date + dayStart);
    }

    private static DateTime MonthFromUtc() => BusinessTime.ToUtc(new DateTime(BusinessTime.Now.Year, BusinessTime.Now.Month, 1));

    /// <summary>type = Masa or Kabinet; empty = both.</summary>
    [Authorize(Policy = AppPermissions.RestaurantTableView)]
    [HttpGet("api/RestaurantTables/summary")]
    public async Task<ActionResult<TableCards>> Tables(
        [FromQuery] int? restaurantId, [FromQuery] RestaurantTableType? type, CancellationToken ct)
        => Ok(await _cards.TablesAsync(_currentUser.CompanyId, restaurantId, type, ct));

    [Authorize(Policy = AppPermissions.ReservationView)]
    [HttpGet("api/Reservations/summary")]
    public async Task<ActionResult<ReservationCards>> Reservations(
        [FromQuery] DateTime? date, [FromQuery] int? restaurantId, CancellationToken ct)
        => Ok(await _cards.ReservationsAsync(_currentUser.CompanyId, restaurantId, (date ?? BusinessTime.Now).Date, ct));

    [Authorize(Policy = AppPermissions.DiscountView)]
    [HttpGet("api/Discounts/summary")]
    public async Task<ActionResult<DiscountCards>> Discounts(CancellationToken ct)
        => Ok(await _cards.DiscountsAsync(_currentUser.CompanyId, BusinessTime.Now.Date, MonthFromUtc(), ct));

    [Authorize(Policy = AppPermissions.OrdersView)]
    [HttpGet("api/Orders/summary")]
    public async Task<ActionResult<OrderCards>> Orders([FromQuery] int? restaurantId, CancellationToken ct)
        => Ok(await _cards.OrdersAsync(_currentUser.CompanyId, restaurantId, await TodayFromUtcAsync(ct), ct));

    [Authorize(Policy = AppPermissions.KitchenView)]
    [HttpGet("api/Kitchen/summary")]
    public async Task<ActionResult<KitchenCards>> Kitchen([FromQuery] int? restaurantId, CancellationToken ct)
        => Ok(await _cards.KitchenAsync(_currentUser.CompanyId, restaurantId, await TodayFromUtcAsync(ct), ct));

    [Authorize(Policy = AppPermissions.RestaurantView)]
    [HttpGet("api/Restaurant/summary")]
    public async Task<ActionResult<BranchCards>> Branches(CancellationToken ct)
        => Ok(await _cards.BranchesAsync(_currentUser.CompanyId, ct));

    [Authorize(Policy = AppPermissions.MenuItemView)]
    [HttpGet("api/qr-menu/summary")]
    public async Task<ActionResult<QrMenuCards>> QrMenu(CancellationToken ct)
        => Ok(await _cards.QrMenuAsync(_currentUser.CompanyId, MonthFromUtc(), ct));
}
