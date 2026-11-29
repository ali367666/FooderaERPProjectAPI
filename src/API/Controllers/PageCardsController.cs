using Application.Reports;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.BackOffice;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// The number cards above the admin lists, for the caller's company (the SuperAdmin: the company picked in the filter).
/// </summary>
[ApiController]
[Authorize]
public class PageCardsController : ControllerBase
{
    private readonly IPageCardsRepository _cards;
    private readonly ICurrentUserService _currentUser;

    private readonly IStockPurchaseRepository _purchases;

    public PageCardsController(IPageCardsRepository cards, IStockPurchaseRepository purchases, ICurrentUserService currentUser)
    {
        _purchases = purchases;
        _cards = cards;
        _currentUser = currentUser;
    }

    [Authorize(Policy = AppPermissions.WarehouseStockView)]
    [HttpGet("api/WarehouseStock/summary")]
    public async Task<ActionResult<WarehouseDocumentCards>> WarehouseDocuments(CancellationToken ct)
        => Ok(await _cards.WarehouseDocumentsAsync(_currentUser.CompanyId, ct));

    [Authorize(Policy = AppPermissions.WarehouseView)]
    [HttpGet("api/Warehouses/summary")]
    public async Task<ActionResult<WarehouseCards>> Warehouses(CancellationToken ct)
        => Ok(await _cards.WarehousesAsync(_currentUser.CompanyId, ct));

    [Authorize(Policy = AppPermissions.StockItemView)]
    [HttpGet("api/StockItem/summary")]
    public async Task<ActionResult<StockItemCards>> StockItems(CancellationToken ct)
        => Ok(await _cards.StockItemsAsync(_currentUser.CompanyId, ct));

    [Authorize(Policy = AppPermissions.StockCategoryView)]
    [HttpGet("api/StockCategory/summary")]
    public async Task<ActionResult<StockCategoryCards>> StockCategories(CancellationToken ct)
        => Ok(await _cards.StockCategoriesAsync(_currentUser.CompanyId, ct));

    [Authorize(Policy = AppPermissions.EmployeeView)]
    [HttpGet("api/Employees/summary")]
    public async Task<ActionResult<EmployeeCards>> Employees(CancellationToken ct)
        => Ok(await _cards.EmployeesAsync(_currentUser.CompanyId, BusinessTime.Now.Date, ct));

    [Authorize(Policy = AppPermissions.WarehouseStockView)]
    [HttpGet("api/WarehouseStockBalance/summary")]
    public async Task<ActionResult<StockBalanceCards>> StockBalances(CancellationToken ct)
        => Ok(await _cards.StockBalancesAsync(_currentUser.CompanyId, ct));

    /// <summary>from / to are business days (a time inside them narrows the period); empty = everything.</summary>
    [Authorize(Policy = AppPermissions.WarehouseStockView)]
    [HttpGet("api/StockMovements/summary")]
    public async Task<ActionResult<StockMovementCards>> StockMovements(
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
    {
        DateTime? fromUtc = from is { } f ? ReportPeriodResolver.StoreFromUtc(f) : null;
        DateTime? toUtc = to is { } t ? ReportPeriodResolver.StoreToUtc(t) : null;
        var today = BusinessTime.ToUtc((BusinessTime.Now - ReportPeriodResolver.DayStart).Date + ReportPeriodResolver.DayStart);
        return Ok(await _cards.StockMovementsAsync(_currentUser.CompanyId, fromUtc, toUtc, today, ct));
    }

    [Authorize(Policy = AppPermissions.StockRequestView)]
    [HttpGet("api/StockRequests/summary")]
    public async Task<ActionResult<StockRequestCards>> StockRequests(CancellationToken ct)
        => Ok(await _cards.StockRequestsAsync(_currentUser.CompanyId, ct));

    [Authorize(Policy = AppPermissions.StockPurchaseView)]
    [HttpGet("api/StockPurchases/summary")]
    public async Task<ActionResult<StockPurchaseCards>> StockPurchases(CancellationToken ct)
    {
        var purchases = (await _purchases.GetAllAsync(ct)).Where(p => p.CompanyId == _currentUser.CompanyId);
        return Ok(StockPurchaseCardsBuilder.Build(purchases));
    }

    [Authorize(Policy = AppPermissions.CounterpartyView)]
    [HttpGet("api/Counterparties/summary")]
    public async Task<ActionResult<CounterpartyCards>> Counterparties(CancellationToken ct)
        => Ok(await _cards.CounterpartiesAsync(_currentUser.CompanyId, ct));

    [Authorize(Policy = AppPermissions.DepartmentView)]
    [HttpGet("api/Departments/summary")]
    public async Task<ActionResult<DepartmentCards>> Departments(CancellationToken ct)
        => Ok(await _cards.DepartmentsAsync(_currentUser.CompanyId, ct));
}
