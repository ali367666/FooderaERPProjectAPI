using Application.StockMovements.Queries.GetStockMovementCards;
using Application.Common.Responce;
using Application.StockMovements.Dtos.Response;
using Application.StockMovements.Queries.SearchStockMovements;
using Application.StockMovements.Queries.SearchStockMovementsPage;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Domain.Constants;

namespace API.Controllers;

[Route("api/[controller]")]
[ApiController]
public class StockMovementsController : ControllerBase
{
    private readonly IMediator _mediator;

    public StockMovementsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("search")]
    [Authorize(Policy = AppPermissions.WarehouseStockView)]
    public async Task<ActionResult<BaseResponse<List<StockMovementListItemResponse>>>> Search(
        [FromQuery] int companyId,
        [FromQuery] string? search,
        [FromQuery] DateTime? fromUtc)
    {
        var result = await _mediator.Send(new SearchStockMovementsQuery(companyId, search, fromUtc));
        if (!result.Success)
            return BadRequest(result);
        return Ok(result);
    }

    /// <summary>One page of the movements, newest first. The list screen uses this; the plain search is for the few days the dashboard needs.</summary>
    [HttpGet("paged")]
    [Authorize(Policy = AppPermissions.WarehouseStockView)]
    public async Task<ActionResult<BaseResponse<PagedResponse<StockMovementListItemResponse>>>> SearchPage(
        [FromQuery] int companyId,
        [FromQuery] string? search,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize)
    {
        var result = await _mediator.Send(new SearchStockMovementsPageQuery(companyId, search, fromUtc, toUtc, page, pageSize));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    /// <summary>from / to are business days (a time inside them narrows the period); empty = everything.</summary>
    [Authorize(Policy = AppPermissions.WarehouseStockView)]
    [HttpGet("summary")]
    public async Task<ActionResult<StockMovementCards>> Summary([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
        => Ok(await _mediator.Send(new GetStockMovementCardsQuery(from, to), ct));
}
