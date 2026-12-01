using Application.EmployeeLeaves.Commands.CreateEmployeeLeave;
using Application.EmployeeLeaves.Commands.DeleteEmployeeLeave;
using Application.EmployeeLeaves.Dtos.Request;
using Application.EmployeeLeaves.Dtos.Response;
using Application.EmployeeLeaves.Queries.GetEmployeeLeaves;
using Domain.Constants;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[ApiController]
[Authorize]
[Route("api/Employees/leaves")]
public class EmployeeLeavesController : ControllerBase
{
    private readonly IMediator _mediator;

    public EmployeeLeavesController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [Authorize(Policy = AppPermissions.EmployeeView)]
    [HttpGet]
    public async Task<ActionResult<List<EmployeeLeaveResponse>>> Get([FromQuery] int? employeeId, CancellationToken ct)
        => Ok(await _mediator.Send(new GetEmployeeLeavesQuery(employeeId), ct));

    [Authorize(Policy = AppPermissions.EmployeeUpdate)]
    [HttpPost]
    public async Task<ActionResult<EmployeeLeaveResponse>> Add([FromBody] SaveEmployeeLeaveRequest request, CancellationToken ct)
        => Ok(await _mediator.Send(new CreateEmployeeLeaveCommand(request), ct));

    [Authorize(Policy = AppPermissions.EmployeeUpdate)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await _mediator.Send(new DeleteEmployeeLeaveCommand(id), ct);
        return NoContent();
    }
}
