using Microsoft.AspNetCore.RateLimiting;
using API.Extensions;
using Application.Company.Commands.Create;
using Application.Company.Commands.Delete;
using Application.Company.Commands.Update;
using Application.Company.Dtos.Request;
using Application.Company.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Domain.Constants;

namespace API.Controllers;

[Route("api/companies")]
[ApiController]
[Authorize]
public class CompanyController(IMediator mediator) : BaseController(mediator)
{
    [Authorize(Policy = AppPermissions.CompanyCreate)]
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateCompanyRequest request,
        CancellationToken cancellationToken)
    {
        var response = await Mediator.Send(new CreateCompanyCommand(request), cancellationToken);
        return response.Success ? Ok(response) : BadRequest(response);
    }

    [EnableRateLimiting(RateLimitingExtensions.Public)]
    [AllowAnonymous]
    [HttpGet("lookup/{companyCode}")]
    public async Task<IActionResult> LookupByCode(
        [FromRoute] string companyCode,
        CancellationToken cancellationToken)
    {
        var response = await Mediator.Send(new GetCompanyByCodeQuery(companyCode), cancellationToken);
        return response.Success ? Ok(response) : NotFound(response);
    }

    [Authorize(Policy = AppPermissions.CompanyView)]
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(
        [FromRoute] int id,
        CancellationToken cancellationToken)
    {
        var response = await Mediator.Send(new GetCompanyByIdQuery(id), cancellationToken);
        return response.Success ? Ok(response) : BadRequest(response);
    }

    /// <summary>Suspends the company (sign-in blocked, data kept) or restores it.</summary>
    [Authorize(Policy = AppPermissions.CompanyUpdate)]
    [HttpPut("{id:int}/archived")]
    public async Task<IActionResult> SetArchived([FromRoute] int id, [FromQuery] bool archived, CancellationToken cancellationToken)
    {
        var response = await Mediator.Send(new Application.Company.Commands.SetArchived.SetCompanyArchivedCommand(id, archived), cancellationToken);
        return response.Success ? Ok(response) : BadRequest(response);
    }

    [Authorize(Policy = AppPermissions.CompanyDelete)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(
        [FromRoute] int id,
        [FromQuery] string? confirmName,
        CancellationToken cancellationToken)
    {
        var response = await Mediator.Send(new DeleteCompanyCommand(id, confirmName), cancellationToken);
        return response.Success ? Ok(response) : BadRequest(response);
    }

    [Authorize(Policy = AppPermissions.CompanyView)]
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        var companies = await Mediator.Send(new GetCompaniesQuery(includeArchived), cancellationToken);
        return Ok(companies);
    }

    [Authorize(Policy = AppPermissions.CompanyUpdate)]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        [FromRoute] int id,
        [FromBody] UpdateCompanyRequest dto,
        CancellationToken cancellationToken)
    {
        var response = await Mediator.Send(new UpdateCompanyCommand(id, dto), cancellationToken);
        return response.Success ? Ok(response) : BadRequest(response);
    }
}