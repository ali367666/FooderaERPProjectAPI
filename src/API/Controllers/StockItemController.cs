using Application.StockItem.Dtos.Response;
using Application.StockItem.Queries.GetStockItemCards;
using Application.StockItem.Commands.Create;
using Application.StockItem.Commands.Delete;
using Application.StockItem.Commands.Patch;
using Application.StockItem.Commands.Update;
using Application.StockItem.Dtos.Request;
using Application.StockItem.Queries;
using Application.StockItem.Queries.GetByCompanyId;
using Application.StockItem.Queries.GetById;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Domain.Constants;

namespace API.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class StockItemController : ControllerBase
{
    private readonly IMediator _mediator;

    public StockItemController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpPost]
    [Authorize(Policy = AppPermissions.StockItemCreate)]
    public async Task<IActionResult> Create([FromBody] StockItemRequest request)
    {
        var result = await _mediator.Send(new CreateStockItemCommand(request));
        return Ok(result);
    }

    [HttpPut("{id}")]
    [Authorize(Policy = AppPermissions.StockItemUpdate)]
    public async Task<IActionResult> Update(int id, [FromBody] StockItemRequest request)
    {
        var result = await _mediator.Send(new UpdateStockItemCommand(id, request));
        return Ok(result);
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = AppPermissions.StockItemDelete)]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _mediator.Send(new DeleteStockItemCommand(id));
        return Ok(result);
    }

    /// <summary>A scanned barcode: the name, type and unit the system already knows for it (the company's own item, else an earlier entry).</summary>
    [HttpGet("barcode/{barcode}")]
    [Authorize(Policy = AppPermissions.StockItemCreate)]
    public async Task<IActionResult> LookupBarcode(string barcode, [FromQuery] int? companyId)
    {
        var result = await _mediator.Send(new Application.StockItem.Queries.LookupStockItemBarcode.LookupStockItemBarcodeQuery(barcode, companyId));
        return Ok(result);
    }

    [HttpGet("{id}")]
    [Authorize(Policy = AppPermissions.StockItemView)]
    public async Task<IActionResult> GetById(int id)
    {
        var result = await _mediator.Send(new GetStockItemByIdQuery(id));
        return Ok(result);
    }

    [HttpGet("company/{companyId}")]
    [Authorize(Policy = AppPermissions.StockItemView)]
    public async Task<IActionResult> GetByCompanyId(int companyId)
    {
        var result = await _mediator.Send(new GetStockItemsByCompanyIdQuery(companyId));
        return Ok(result);
    }

    [HttpGet]
    [Authorize(Policy = AppPermissions.StockItemView)]
    public async Task<IActionResult> GetAll([FromQuery] GetAllStockItemsRequest request)
    {
        var result = await _mediator.Send(new GetAllStockItemsQuery(request));
        return Ok(result);
    }
    [HttpPatch("{id}")]
    [Authorize(Policy = AppPermissions.StockItemUpdate)]
    public async Task<IActionResult> Patch(int id, [FromBody] PatchStockItemRequest request)
    {
        var result = await _mediator.Send(new PatchStockItemCommand(id, request));
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.StockItemView)]
    [HttpGet("summary")]
    public async Task<ActionResult<StockItemCards>> Summary(CancellationToken ct)
        => Ok(await _mediator.Send(new GetStockItemCardsQuery(), ct));
}