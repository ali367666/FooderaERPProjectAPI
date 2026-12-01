using Domain.Enums;
using Application.RestaurantTables.Dtos.Response;
using Application.RestaurantTables.Queries.GetTableCards;
using Application.RestaurantTable.Dtos.Response;
using Application.RestaurantTable.Commands.UpdateLayout;
using Application.RestaurantTable.Commands.UpdateSection;
using Application.RestaurantTable.Dtos.Request;
using Application.RestaurantTables.Commands.Create;
using Application.RestaurantTables.Commands.CreateBulk;
using Application.RestaurantTables.Commands.Delete;
using Application.RestaurantTables.Commands.EnsureStoreSaleTable;
using Application.RestaurantTables.Commands.Update;
using Application.RestaurantTables.Dtos;
using Application.RestaurantTables.Queries.GetAll;
using Application.RestaurantTables.Queries.GetById;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Domain.Constants;

namespace WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RestaurantTablesController : ControllerBase
{
    private readonly IMediator _mediator;

    public RestaurantTablesController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [Authorize(Policy = AppPermissions.RestaurantTableCreate)]
    [HttpPost]
    public async Task<ActionResult<RestaurantTableResponse>> Create(
        [FromBody] CreateRestaurantTableCommand command,
        CancellationToken cancellationToken)
    {
        var response = await _mediator.Send(command, cancellationToken);
        return Ok(response);
    }

    /// <summary>Creates many tables of one hall at once, named and placed on the floor plan automatically.</summary>
    [Authorize(Policy = AppPermissions.RestaurantTableCreate)]
    [HttpPost("bulk")]
    public async Task<ActionResult<CreateRestaurantTablesBulkResponse>> CreateBulk(
        [FromBody] CreateRestaurantTablesBulkRequest request,
        CancellationToken cancellationToken)
    {
        var response = await _mediator.Send(new CreateRestaurantTablesBulkCommand(request), cancellationToken);
        return Ok(response);
    }

    [Authorize(Policy = AppPermissions.RestaurantTableUpdate)]
    [HttpPut("{id}")]
    public async Task<ActionResult<RestaurantTableResponse>> Update(
        int id,
        [FromBody] UpdateRestaurantTableRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateRestaurantTableCommand
        {
            Id = id,
            Request = request
        };

        var response = await _mediator.Send(command, cancellationToken);
        return Ok(response);
    }

    [Authorize(Policy = AppPermissions.RestaurantTableView)]
    [HttpGet("{id}")]
    public async Task<ActionResult<RestaurantTableResponse>> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        var response = await _mediator.Send(new GetRestaurantTableByIdQuery { Id = id }, cancellationToken);
        return Ok(response);
    }

    [Authorize(Policy = AppPermissions.RestaurantTableView)]
    [HttpGet]
    public async Task<ActionResult<List<RestaurantTableResponse>>> GetAll(CancellationToken cancellationToken)
    {
        var response = await _mediator.Send(new GetAllRestaurantTablesQuery(), cancellationToken);
        return Ok(response);
    }

    [Authorize(Policy = AppPermissions.RestaurantTableDelete)]
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _mediator.Send(new DeleteRestaurantTableCommand { Id = id }, cancellationToken);
        return NoContent();
    }

    [Authorize(Policy = AppPermissions.RestaurantTableUpdate)]
    [HttpPut("{id}/layout")]
    public async Task<ActionResult<RestaurantTableResponse>> UpdateLayout(
        int id,
        [FromBody] UpdateTableLayoutRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateTableLayoutCommand { Id = id, Request = request };
        var response = await _mediator.Send(command, cancellationToken);
        return Ok(response);
    }

    [Authorize(Policy = AppPermissions.RestaurantSectionUpdate)]
    [HttpPut("{id}/section")]
    public async Task<ActionResult<RestaurantTableResponse>> UpdateSection(
        int id,
        [FromQuery] int? sectionId,
        CancellationToken cancellationToken)
    {
        var response = await _mediator.Send(new UpdateTableSectionCommand(id, sectionId), cancellationToken);
        return Ok(response);
    }

    /// <summary>
    /// Mağaza rejimi (Data Seçimi) üçün restoranın gizli satış "masasını" tapır və ya yaradır.
    /// Xüsusi icazə tələb etmir — istənilən avtorizasiya edilmiş POS sessiyası çağıra bilər.
    /// </summary>
    [Authorize]
    [HttpPost("ensure-store-sale-table")]
    public async Task<ActionResult<Application.Common.Responce.BaseResponse<int>>> EnsureStoreSaleTable(
        [FromQuery] int restaurantId,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new EnsureStoreSaleTableCommand(restaurantId), cancellationToken);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    /// <summary>type = Masa or Kabinet; empty = both.</summary>
    [Authorize(Policy = AppPermissions.RestaurantTableView)]
    [HttpGet("summary")]
    public async Task<ActionResult<TableCards>> Summary([FromQuery] int? restaurantId, [FromQuery] RestaurantTableType? type, CancellationToken ct)
        => Ok(await _mediator.Send(new GetTableCardsQuery(restaurantId, type), ct));
}