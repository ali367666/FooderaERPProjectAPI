using Application.Analytics.Dtos;
using Application.Analytics.Queries;
using Domain.Constants;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AnalyticsController : ControllerBase
{
    private readonly IMediator _mediator;

    public AnalyticsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [Authorize(Policy = AppPermissions.AnalyticsView)]
    [HttpGet("dashboard")]
    public async Task<ActionResult<DashboardAnalyticsResponse>> GetDashboard(
        [FromQuery] int? restaurantId,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetDashboardAnalyticsQuery { RestaurantId = restaurantId }, cancellationToken);
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.AnalyticsView)]
    [HttpGet("food-cost")]
    public async Task<ActionResult<List<FoodCostResponse>>> GetFoodCost(
        [FromQuery] int? restaurantId,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetFoodCostQuery { RestaurantId = restaurantId }, cancellationToken);
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.AnalyticsView)]
    [HttpGet("food-cost/summary")]
    public async Task<ActionResult<FoodCostSummaryResponse>> GetFoodCostSummary([FromQuery] int? restaurantId, CancellationToken cancellationToken)
    {
        var items = await _mediator.Send(new GetFoodCostQuery { RestaurantId = restaurantId }, cancellationToken);
        var costed = items.Where(x => x.HasRecipe).ToList();
        return Ok(new FoodCostSummaryResponse
        {
            AverageFoodCostPercent = costed.Count == 0 ? 0 : Math.Round(costed.Average(x => x.FoodCostPercentage), 1),
            AverageMarginPercent = costed.Count == 0 ? 0 : Math.Round(costed.Average(x => x.GrossProfitMargin), 1),
            HighCostCount = costed.Count(x => x.FoodCostPercentage > 40),
            WithoutRecipeCount = items.Count - costed.Count,
            MissingCostCount = costed.Count(x => x.HasMissingCost)
        });
    }

    /// <summary>Paid receipts of a period, narrowed by text, table, waiter, payment method, bank, amount and time of day; paged.</summary>
    [Authorize(Policy = AppPermissions.PosZReport)]
    [HttpGet("receipts")]
    public async Task<ActionResult<SalesReceiptsResponse>> SearchReceipts(
        [FromQuery] SalesReceiptFilter filter,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new Application.Analytics.Queries.SearchSalesReceipts.SearchSalesReceiptsQuery(filter), cancellationToken);
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.PosZReport)]
    [HttpGet("z-report")]
    public async Task<ActionResult<SalesReportResponse>> GetZReport(
        [FromQuery] DateTime from,
        [FromQuery] DateTime to,
        [FromQuery] int? restaurantId,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetSalesReportQuery(from, to, restaurantId), cancellationToken);
        return Ok(result);
    }
}
